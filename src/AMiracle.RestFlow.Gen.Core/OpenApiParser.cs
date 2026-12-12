using System.Security.Cryptography;
using AMiracle.RestFlow.Gen.Core.Internal;
using AMiracle.RestFlow.Gen.Core.Model;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Reader;

namespace AMiracle.RestFlow.Gen.Core;

/// <summary>
/// Parses an OpenAPI 3.0/3.1/3.2 document, JSON or YAML (from a local file or a URL), and normalizes it into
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

        // Hash the original bytes so identical input produces an identical spec hash.
        var specHash = Convert.ToHexString(SHA256.HashData(bytes));

        // Microsoft.OpenApi 3.x reads 3.0, 3.1 and 3.2 natively; YAML needs its reader registered.
        var settings = new OpenApiReaderSettings();
        settings.AddYamlReader();

        using var stream = new MemoryStream(bytes);
        var read = await OpenApiDocument.LoadAsync(stream, DetectFormat(bytes), settings, ct).ConfigureAwait(false);
        if (read.Diagnostic?.Errors is { Count: > 0 } errors)
        {
            var msg = string.Join("; ", errors.Select(e => $"{e.Pointer}: {e.Message}"));
            throw new InvalidOperationException($"OpenAPI parse errors: {msg}");
        }
        var doc = read.Document ?? throw new InvalidOperationException("The OpenAPI document could not be read.");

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

    /// <summary>JSON documents open with <c>{</c>; anything else is read as YAML.</summary>
    private static string DetectFormat(byte[] bytes)
    {
        var text = bytes.AsSpan();
        if (text.StartsWith("﻿"u8)) text = text[3..];
        foreach (var b in text)
        {
            if (b is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n') continue;
            return b == (byte)'{' ? "json" : "yaml";
        }
        return "json";
    }

    // ---------- Schema-model helpers ----------
    //
    // Microsoft.OpenApi 3.x models a schema's type as JSON Schema does: a set of flags. A 3.0
    // `nullable: true` and a 3.1 `type: [T, "null"]` both arrive as T | Null, so nullability is
    // one check for every spec version, and a type is "single" once Null is set aside.

    /// <summary>The schema's type with <see cref="JsonSchemaType.Null"/> removed; <c>0</c> or <c>null</c> means any.</summary>
    private static JsonSchemaType? CoreType(IOpenApiSchema schema)
        => schema.Type is { } t ? t & ~JsonSchemaType.Null : null;

    private static bool IsNullable(IOpenApiSchema schema)
        => schema.Type is { } t && t.HasFlag(JsonSchemaType.Null);

    /// <summary>More than one non-null type, e.g. 3.1 <c>type: ["string", "integer"]</c>.</summary>
    private static bool IsMultiType(IOpenApiSchema schema)
        => CoreType(schema) is { } t && t != 0 && (t & (t - 1)) != 0;

    private static bool IsType(IOpenApiSchema schema, JsonSchemaType type) => CoreType(schema) == type;

    /// <summary>The component name a <c>$ref</c> points at, or <c>null</c> for an inline schema.</summary>
    private static string? ReferenceId(IOpenApiSchema schema) => (schema as OpenApiSchemaReference)?.Reference.Id;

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

    private static bool IsNonDiscriminatedUnion(IOpenApiSchema schema)
    {
        if (schema.AnyOf is { Count: > 0 }) return true;
        if (schema.OneOf is { Count: > 0 } && string.IsNullOrEmpty(schema.Discriminator?.PropertyName)) return true;
        // A 3.1 multi-type schema is a union too; the 1.6-era shim lowered it to anyOf for this path.
        if (IsMultiType(schema)) return true;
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

            if (schema.Enum is { Count: > 0 } && IsType(schema, JsonSchemaType.String))
            {
                result.Add(new SchemaModel
                {
                    Name = name,
                    Kind = SchemaKind.Enum,
                    Description = schema.Description,
                    // String members only; a JSON null member (nullable enum) has no C# name.
                    EnumValues = schema.Enum
                        .OfType<System.Text.Json.Nodes.JsonValue>()
                        .Select(v => v.TryGetValue<string>(out var s) ? s : null)
                        .OfType<string>()
                        .ToArray(),
                });
                continue;
            }

            if (schema.Discriminator?.PropertyName is { } disc && schema.OneOf is { Count: > 0 })
            {
                var derived = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var branch in schema.OneOf)
                {
                    if (ReferenceId(branch) is { } id)
                    {
                        var mappedKey = schema.Discriminator.Mapping
                            ?.FirstOrDefault(kv => string.Equals(kv.Value.Reference.Id, id, StringComparison.Ordinal)).Key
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
                .Select(ReferenceId)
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

    private static IReadOnlyList<PropertyModel> ExtractProperties(IOpenApiSchema schema, ParseContext ctx)
    {
        var props = new List<PropertyModel>();
        var config = ctx.Config;

        // Flatten properties from allOf composition and direct properties.
        var sources = new List<IOpenApiSchema> { schema };
        if (schema.AllOf is { Count: > 0 })
            sources.AddRange(schema.AllOf.Where(a => ReferenceId(a) is null)); // inline allOf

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

    private static bool IsReservedHeader(string name)
        => name.Equals("Accept", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Authorization", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Give every parameter of one method a distinct C# name. A query <c>status</c> and a header
    /// <c>Status</c> both camel-case to <c>status</c>; the later one becomes <c>statusHeader</c>.
    /// Names the emitter adds itself (<c>body</c>, <c>fields</c>, <c>cancellationToken</c>) are taken too.
    /// </summary>
    private static void UniquifyParameterNames(List<ParameterModel> path, List<ParameterModel> query, List<ParameterModel> header)
    {
        var used = new HashSet<string>(StringComparer.Ordinal) { "body", "fields", "cancellationToken", "_req" };
        Rename(path, "Path");
        Rename(query, "Query");
        Rename(header, "Header");

        void Rename(List<ParameterModel> list, string suffix)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                var name = p.CSharpName;
                if (used.Contains(name)) name = p.CSharpName.TrimStart('@') + suffix;
                for (int n = 2; used.Contains(name); n++) name = p.CSharpName.TrimStart('@') + suffix + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
                used.Add(name);
                if (name != p.CSharpName)
                    list[i] = new ParameterModel { WireName = p.WireName, CSharpName = name, Type = p.Type, IsRequired = p.IsRequired, Description = p.Description };
            }
        }
    }

    private static bool ResolveNullable(IOpenApiSchema schema, bool isRequired, GeneratorConfig config) =>
        config.Nullable switch
        {
            "always" => true,
            "never" => false,
            _ => IsNullable(schema) || !isRequired,
        };

    internal static TypeRef ResolveType(IOpenApiSchema schema, bool nullable, ParseContext ctx)
    {
        var config = ctx.Config;

        if (ReferenceId(schema) is { } id)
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

        if (IsType(schema, JsonSchemaType.Array) && schema.Items is not null)
        {
            var itemNullable = IsNullable(schema.Items); // items nullability is independent of container
            var item = ResolveType(schema.Items, itemNullable, ctx);
            return TypeRef.Array(item, nullable);
        }

        if (IsType(schema, JsonSchemaType.Object) && schema.AdditionalProperties is not null)
        {
            var valueType = ResolveType(schema.AdditionalProperties, IsNullable(schema.AdditionalProperties), ctx);
            return TypeRef.Dictionary(valueType, nullable);
        }

        return OpenApiTypeMap.Primitive(CoreType(schema), schema.Format, nullable);
    }

    private static IReadOnlyList<ServiceModel> ExtractServices(OpenApiDocument doc, ParseContext ctx)
    {
        var config = ctx.Config;
        var byTag = new Dictionary<string, List<OperationModel>>(StringComparer.Ordinal);

        foreach (var (path, pathItem) in doc.Paths.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            // Keyed by HttpMethod now (was the OperationType enum). Upper-case method names sort in
            // the same order the enum names did, so operation order — and the goldens — hold.
            foreach (var (method, op) in (pathItem.Operations ?? []).OrderBy(kv => kv.Key.Method.ToUpperInvariant(), StringComparer.Ordinal))
            {
                // Tags are an ISet now; the reader fills it in document order, so "first tag" still
                // means the first one the spec lists.
                var tag = op.Tags?.FirstOrDefault()?.Name ?? "Default";
                var opModel = BuildOperation(path, method.Method.ToUpperInvariant(), op, ctx);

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

        foreach (var p in op.Parameters ?? [])
        {
            // Only possible for an unresolved parameter $ref — a broken spec, not something to guess at.
            var wireName = p.Name ?? throw new InvalidOperationException(
                $"A parameter of {httpMethod} {path} has no name (unresolved $ref?).");

            var nullable = ResolveNullable(p.Schema ?? new OpenApiSchema(), p.Required, config);
            var type = p.Schema is null ? TypeRef.Primitive("string", nullable) : ResolveType(p.Schema, nullable, ctx);
            var model = new ParameterModel
            {
                WireName = wireName,
                CSharpName = Names.Camel(wireName),
                Type = type,
                IsRequired = p.Required,
                Description = p.Description,
            };
            switch (p.In)
            {
                case ParameterLocation.Path: pathParams.Add(model); break;
                case ParameterLocation.Query: queryParams.Add(model); break;
                // OpenAPI: a header parameter named Accept, Content-Type or Authorization "SHALL be
                // ignored" — content negotiation and auth belong to the client, not the method.
                case ParameterLocation.Header when !IsReservedHeader(wireName): headerParams.Add(model); break;
            }
        }

        UniquifyParameterNames(pathParams, queryParams, headerParams);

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
