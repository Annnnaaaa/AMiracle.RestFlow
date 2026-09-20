using System.Security.Cryptography;
using AMiracle.RestFlow.Gen.Core.Internal;
using AMiracle.RestFlow.Gen.Core.Model;
using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Readers;

namespace AMiracle.RestFlow.Gen.Core;

/// <summary>
/// Parses an OpenAPI 3.0/3.1 document (from a local file or a URL) and normalizes it into
/// the generator's intermediate <see cref="ApiModel"/>. The parser is deterministic:
/// schemas and operations are emitted in stable ordered positions for clean git diffs.
/// </summary>
public sealed class OpenApiParser
{
    /// <summary>Parse the spec at <paramref name="specPath"/> (local file or <c>http(s):</c> URL) under <paramref name="config"/>.</summary>
    public async Task<ApiModel> ParseAsync(string specPath, GeneratorConfig config, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(specPath)) throw new ArgumentException("Spec path is required.", nameof(specPath));

        byte[] bytes;
        if (Uri.TryCreate(specPath, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            using var http = new HttpClient();
            bytes = await http.GetByteArrayAsync(uri, ct).ConfigureAwait(false);
        }
        else
        {
            bytes = await File.ReadAllBytesAsync(specPath, ct).ConfigureAwait(false);
        }

        // Hash the *original* bytes so identical input produces an identical spec hash
        // regardless of whether the 3.1 → 3.0 shim rewrites the document.
        var specHash = Convert.ToHexString(SHA256.HashData(bytes));

        var normalized = Internal.OpenApi31Shim.NormalizeIfNeeded(bytes);
        using var stream = new MemoryStream(normalized);
        var doc = new OpenApiStreamReader().Read(stream, out var diag);
        if (diag.Errors.Count > 0)
        {
            var msg = string.Join("; ", diag.Errors.Select(e => $"{e.Pointer}: {e.Message}"));
            throw new InvalidOperationException($"OpenAPI parse errors: {msg}");
        }

        var ctx = new ParseContext(config);
        // Pass 1: identify schemas that must be aliased to JsonElement.
        PreparseAliases(doc, ctx);

        var schemas = ExtractSchemas(doc, ctx);
        var services = ExtractServices(doc, ctx);

        return new ApiModel
        {
            Namespace = config.Namespace,
            ClientName = config.ClientName,
            Title = doc.Info?.Title,
            Version = doc.Info?.Version,
            SpecHash = specHash,
            Schemas = schemas,
            Services = services,
            Warnings = ctx.Warnings.ToArray(),
        };
    }

    /// <summary>Parser state threaded through the extraction passes.</summary>
    internal sealed class ParseContext
    {
        public ParseContext(GeneratorConfig config) { Config = config; }
        public GeneratorConfig Config { get; }

        /// <summary>Spec-names of schemas that must be replaced with <c>JsonElement</c> in every reference site.</summary>
        public HashSet<string> JsonElementAliases { get; } = new(StringComparer.Ordinal);

        public List<string> Warnings { get; } = new();
    }

    private static void PreparseAliases(OpenApiDocument doc, ParseContext ctx)
    {
        if (doc.Components?.Schemas is null) return;

        foreach (var (specName, schema) in doc.Components.Schemas)
        {
            if (IsNonDiscriminatedUnion(schema))
            {
                ctx.JsonElementAliases.Add(specName);
                ctx.Warnings.Add($"Schema '{specName}' is an anyOf / non-discriminated oneOf — downgraded to System.Text.Json.JsonElement.");
            }
        }
    }

    private static bool IsNonDiscriminatedUnion(OpenApiSchema schema)
    {
        if (schema.AnyOf is { Count: > 0 }) return true;
        if (schema.OneOf is { Count: > 0 } && string.IsNullOrEmpty(schema.Discriminator?.PropertyName)) return true;
        return false;
    }

    private static IReadOnlyList<SchemaModel> ExtractSchemas(OpenApiDocument doc, ParseContext ctx)
    {
        var result = new List<SchemaModel>();
        if (doc.Components?.Schemas is null) return result;
        var config = ctx.Config;

        foreach (var (specName, schema) in doc.Components.Schemas.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (config.TypeMappings.ContainsKey(specName)) continue; // mapped externally; skip emission
            if (ctx.JsonElementAliases.Contains(specName)) continue; // aliased to JsonElement; no record emitted

            var name = Names.TypeName(specName);
            if (!string.Equals(name, Names.Pascal(specName), StringComparison.Ordinal))
                ctx.Warnings.Add($"Schema '{specName}' collides with a type the generated files import; emitted as '{name}'.");

            if (schema.Enum is { Count: > 0 } && string.Equals(schema.Type, "string", StringComparison.Ordinal))
            {
                result.Add(new SchemaModel
                {
                    Name = name,
                    Kind = SchemaKind.Enum,
                    Description = schema.Description,
                    EnumValues = schema.Enum
                        .OfType<Microsoft.OpenApi.Any.OpenApiString>()
                        .Select(v => v.Value)
                        .ToArray(),
                });
                continue;
            }

            if (schema.Discriminator?.PropertyName is { } disc && schema.OneOf is { Count: > 0 })
            {
                var derived = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var branch in schema.OneOf)
                {
                    if (branch.Reference is { Id: { } id })
                    {
                        var mappedKey = schema.Discriminator.Mapping
                            ?.FirstOrDefault(kv => kv.Value.EndsWith("/" + id, StringComparison.Ordinal)).Key
                            ?? id;
                        derived[mappedKey] = Names.TypeName(id);
                    }
                }
                result.Add(new SchemaModel
                {
                    Name = name,
                    Kind = SchemaKind.Polymorphic,
                    Description = schema.Description,
                    Discriminator = disc,
                    DerivedTypes = derived,
                });
                continue;
            }

            var properties = ExtractProperties(schema, ctx);
            var baseName = schema.AllOf?
                .Select(a => a.Reference?.Id)
                .FirstOrDefault(id => id is not null);

            result.Add(new SchemaModel
            {
                Name = name,
                Kind = SchemaKind.Record,
                Description = schema.Description,
                BaseName = baseName is null ? null : Names.TypeName(baseName),
                Properties = properties,
            });
        }

        return result;
    }

    private static IReadOnlyList<PropertyModel> ExtractProperties(OpenApiSchema schema, ParseContext ctx)
    {
        var props = new List<PropertyModel>();
        var config = ctx.Config;

        // Flatten properties from allOf composition and direct properties.
        var sources = new List<OpenApiSchema> { schema };
        if (schema.AllOf is { Count: > 0 })
            sources.AddRange(schema.AllOf.Where(a => a.Reference is null)); // inline allOf

        var required = new HashSet<string>(schema.Required ?? new HashSet<string>(), StringComparer.Ordinal);
        foreach (var extra in sources.Skip(1))
            foreach (var r in extra.Required ?? new HashSet<string>())
                required.Add(r);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var src in sources)
        {
            if (src.Properties is null) continue;
            foreach (var (propName, propSchema) in src.Properties.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                if (!seen.Add(propName)) continue;
                var isRequired = required.Contains(propName);
                var nullable = ResolveNullable(propSchema, isRequired, config);
                var type = ResolveType(propSchema, nullable, ctx);

                props.Add(new PropertyModel
                {
                    Name = Names.Pascal(propName),
                    JsonName = propName,
                    Type = type,
                    IsRequired = isRequired,
                    Description = propSchema.Description,
                });
            }
        }

        return props;
    }

    private static bool ResolveNullable(OpenApiSchema schema, bool isRequired, GeneratorConfig config) =>
        config.Nullable switch
        {
            "always" => true,
            "never" => false,
            _ => schema.Nullable || !isRequired,
        };

    internal static TypeRef ResolveType(OpenApiSchema schema, bool nullable, ParseContext ctx)
    {
        var config = ctx.Config;

        if (schema.Reference is { Id: { } id })
        {
            if (config.TypeMappings.TryGetValue(id, out var mapped))
                return TypeRef.Primitive(mapped, nullable);
            if (ctx.JsonElementAliases.Contains(id))
                return TypeRef.Primitive("System.Text.Json.JsonElement", nullable);
            return TypeRef.Schema(Names.TypeName(id), nullable);
        }

        if (IsNonDiscriminatedUnion(schema))
        {
            ctx.Warnings.Add("Inline anyOf / non-discriminated oneOf — downgraded to System.Text.Json.JsonElement.");
            return TypeRef.Primitive("System.Text.Json.JsonElement", nullable);
        }

        if (string.Equals(schema.Type, "array", StringComparison.Ordinal) && schema.Items is not null)
        {
            var itemNullable = schema.Items.Nullable; // items nullability is independent of container
            var item = ResolveType(schema.Items, itemNullable, ctx);
            return TypeRef.Array(item, nullable);
        }

        if (string.Equals(schema.Type, "object", StringComparison.Ordinal) && schema.AdditionalProperties is not null)
        {
            var valueType = ResolveType(schema.AdditionalProperties, schema.AdditionalProperties.Nullable, ctx);
            return TypeRef.Dictionary(valueType, nullable);
        }

        return OpenApiTypeMap.Primitive(schema, nullable);
    }

    private static IReadOnlyList<ServiceModel> ExtractServices(OpenApiDocument doc, ParseContext ctx)
    {
        var config = ctx.Config;
        var byTag = new Dictionary<string, List<OperationModel>>(StringComparer.Ordinal);

        foreach (var (path, pathItem) in doc.Paths.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            foreach (var (method, op) in pathItem.Operations.OrderBy(kv => kv.Key.ToString(), StringComparer.Ordinal))
            {
                var tag = op.Tags?.FirstOrDefault()?.Name ?? "Default";
                var opModel = BuildOperation(path, method.ToString().ToUpperInvariant(), op, ctx);

                if (!byTag.TryGetValue(tag, out var ops))
                {
                    ops = new List<OperationModel>();
                    byTag[tag] = ops;
                }
                ops.Add(opModel);
            }
        }

        var services = new List<ServiceModel>();
        foreach (var (tag, ops) in byTag.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var renamed = config.TagRenames.TryGetValue(tag, out var r) ? r : tag;
            var pascal = Names.Pascal(renamed);
            services.Add(new ServiceModel
            {
                Tag = tag,
                InterfaceName = "I" + pascal,
                ClassName = pascal,
                Operations = ops,
            });
        }
        return services;
    }

    private static OperationModel BuildOperation(string path, string httpMethod, OpenApiOperation op, ParseContext ctx)
    {
        var config = ctx.Config;
        var opId = string.IsNullOrWhiteSpace(op.OperationId)
            ? Names.Pascal(httpMethod.ToLowerInvariant() + "_" + path.Replace("/", "_").Replace("{", "").Replace("}", ""))
            : Names.Pascal(op.OperationId);

        var methodName = opId.EndsWith("Async", StringComparison.Ordinal) ? opId : opId + "Async";

        var pathParams = new List<ParameterModel>();
        var queryParams = new List<ParameterModel>();
        var headerParams = new List<ParameterModel>();

        foreach (var p in op.Parameters ?? Array.Empty<OpenApiParameter>())
        {
            var nullable = ResolveNullable(p.Schema ?? new OpenApiSchema(), p.Required, config);
            var type = p.Schema is null ? TypeRef.Primitive("string", nullable) : ResolveType(p.Schema, nullable, ctx);
            var model = new ParameterModel
            {
                WireName = p.Name,
                CSharpName = Names.Camel(p.Name),
                Type = type,
                IsRequired = p.Required,
                Description = p.Description,
            };
            switch (p.In)
            {
                case ParameterLocation.Path: pathParams.Add(model); break;
                case ParameterLocation.Query: queryParams.Add(model); break;
                case ParameterLocation.Header: headerParams.Add(model); break;
            }
        }

        // FieldMask detection: a query named config.FieldMaskKey whose schema is an array of strings
        // (or simply a string, which we treat as the comma-separated form).
        bool hasFieldMask = false;
        var filteredQuery = new List<ParameterModel>();
        foreach (var q in queryParams)
        {
            if (!hasFieldMask && string.Equals(q.WireName, config.FieldMaskKey, StringComparison.OrdinalIgnoreCase))
            {
                hasFieldMask = true;
                continue; // field mask is represented separately, not as a plain query param
            }
            filteredQuery.Add(q);
        }

        BodyModel? body = null;
        if (op.RequestBody?.Content is { Count: > 0 } content)
        {
            // Prefer application/json; fall back to first media type.
            var mediaType = content.FirstOrDefault(kv => kv.Key.Contains("json", StringComparison.OrdinalIgnoreCase))
                .Value ?? content.First().Value;
            if (mediaType.Schema is not null)
            {
                var nullable = !op.RequestBody.Required;
                body = new BodyModel
                {
                    Type = ResolveType(mediaType.Schema, nullable, ctx),
                    IsRequired = op.RequestBody.Required,
                    ContentType = content.ContainsKey("application/json") ? "application/json" : content.Keys.First(),
                    Description = op.RequestBody.Description,
                };
            }
        }

        TypeRef? responseType = null;
        if (op.Responses is not null)
        {
            // Pick the lowest 2xx response with a JSON body.
            var twoHundred = op.Responses
                .Where(r => r.Key.StartsWith("2", StringComparison.Ordinal) || r.Key == "default")
                .OrderBy(r => r.Key, StringComparer.Ordinal)
                .FirstOrDefault(r => r.Value.Content?.Any(c => c.Key.Contains("json", StringComparison.OrdinalIgnoreCase)) == true);
            if (twoHundred.Value?.Content is { } rc)
            {
                var json = rc.FirstOrDefault(c => c.Key.Contains("json", StringComparison.OrdinalIgnoreCase)).Value;
                if (json?.Schema is not null)
                    responseType = ResolveType(json.Schema, nullable: true, ctx);
            }
        }

        return new OperationModel
        {
            OperationId = opId,
            MethodName = methodName,
            HttpMethod = httpMethod,
            PathTemplate = path,
            Summary = op.Summary,
            Description = op.Description,
            PathParameters = pathParams,
            QueryParameters = filteredQuery,
            HeaderParameters = headerParams,
            Body = body,
            ResponseType = responseType,
            HasFieldMask = hasFieldMask,
            FieldMaskKey = hasFieldMask ? config.FieldMaskKey : null,
        };
    }
}
