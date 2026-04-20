using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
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
    /// Defaults to a case-insensitive profile with enum-string conversion.
    /// </summary>
    public JsonSerializerOptions JsonOptions { get; set; } = CreateDefaultJsonOptions();

    /// <summary>
    /// Query-string formatter used when a request has ad-hoc query parameters.
    /// Defaults to <see cref="DefaultQueryFormatter"/> (OpenAPI <c>form</c>/<c>explode=true</c>).
    /// </summary>
    public IQueryFormatter QueryFormatter { get; set; } = DefaultQueryFormatter.Instance;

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
