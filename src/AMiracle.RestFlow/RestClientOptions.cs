using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using AMiracle.RestFlow.FieldMask;
using AMiracle.RestFlow.Query;

namespace AMiracle.RestFlow;

/// <summary>
/// Configuration for a <see cref="RestClient"/>.
/// </summary>
public sealed class RestClientOptions
{
    /// <summary>
    /// Base address for relative request paths. If <c>null</c>, the caller must pass
    /// absolute URIs or set it on the underlying <see cref="HttpClient"/>.
    /// </summary>
    public string? BaseAddress { get; set; }

    /// <summary>
    /// <see cref="JsonSerializerOptions"/> used for request bodies and typed response deserialization.
    /// Defaults to <see cref="JsonSerializerDefaults.Web"/> — camelCase names, case-insensitive
    /// matching on read — with <c>null</c> properties omitted on write.
    /// </summary>
    /// <remarks>
    /// Enums are serialized as numbers unless the enum itself opts in, which is what generated
    /// enums do (<c>[JsonConverter(typeof(JsonStringEnumConverter))]</c> on the type). That keeps
    /// the default AOT-friendly. To get strings for hand-written enums across the board, add the
    /// converter yourself — preferring the generic form under AOT:
    /// <code>
    /// options.JsonOptions.Converters.Add(new JsonStringEnumConverter&lt;OrderStatus&gt;());
    /// </code>
    /// </remarks>
    public JsonSerializerOptions JsonOptions { get; set; } = CreateDefaultJsonOptions();

    /// <summary>
    /// Query-string formatter used when a request has ad-hoc query parameters.
    /// Defaults to <see cref="DefaultQueryFormatter"/> (OpenAPI <c>form</c>/<c>explode=true</c>).
    /// </summary>
    public IQueryFormatter QueryFormatter { get; set; } = DefaultQueryFormatter.Instance;

    /// <summary>
    /// Formatter used to render <see cref="FieldMask{T}"/> values into query parameters.
    /// Defaults to <see cref="FieldMaskFormatters.RepeatedKey"/> (matches ASP.NET model binding).
    /// Switch to <see cref="FieldMaskFormatters.CommaSeparated"/> for Google/GCP-style APIs.
    /// </summary>
    public IFieldMaskFormatter FieldMaskFormatter { get; set; } = FieldMaskFormatters.RepeatedKey;

    /// <summary>
    /// Query-string key used for field masks when a caller does not provide one.
    /// Defaults to <c>"fields"</c>.
    /// </summary>
    public string DefaultFieldMaskKey { get; set; } = "fields";

    /// <summary>
    /// Content type of a serialized <c>PATCH</c> body. Defaults to <c>application/json</c>, which
    /// every mainstream server framework parses. Set it to <c>application/merge-patch+json</c> to
    /// label bodies as RFC 7396 merge patches for servers that expect that type — Express,
    /// Rails and Django REST Framework do not parse it by default.
    /// A <see cref="Patches.JsonPatch"/> body is always sent as <c>application/json-patch+json</c>.
    /// </summary>
    public string PatchMediaType { get; set; } = "application/json";

    /// <summary>
    /// Headers attached to every outgoing request. Values are set on the request itself,
    /// not on the shared <see cref="HttpClient"/>, so they compose safely with
    /// <see cref="IHttpClientFactory"/>.
    /// </summary>
    public IDictionary<string, string> DefaultHeaders { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    [UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "Default reflection resolver is opt-in via attributed public API; AOT callers set JsonOptions.TypeInfoResolver themselves.")]
    [UnconditionalSuppressMessage("AOT", "IL3050",
        Justification = "Same as above.")]
    private static JsonSerializerOptions CreateDefaultJsonOptions() =>
        new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
}
