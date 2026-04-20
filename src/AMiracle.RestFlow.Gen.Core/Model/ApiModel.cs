namespace AMiracle.RestFlow.Gen.Core.Model;

/// <summary>
/// The normalized intermediate representation of an OpenAPI document.
/// Emitters consume this and know nothing about OpenAPI.
/// </summary>
public sealed class ApiModel
{
    public string Namespace { get; init; } = "Generated";
    public string ClientName { get; init; } = "Client";
    public string? Title { get; init; }
    public string? Version { get; init; }
    public string? SpecHash { get; init; }

    public IReadOnlyList<SchemaModel> Schemas { get; init; } = Array.Empty<SchemaModel>();
    public IReadOnlyList<ServiceModel> Services { get; init; } = Array.Empty<ServiceModel>();

    /// <summary>
    /// Non-fatal findings surfaced during parsing — e.g. "schema X is a non-discriminated oneOf
    /// and was downgraded to JsonElement". Callers can surface these in their build output.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
}
