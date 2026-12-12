namespace AMiracle.RestFlow.Gen.Core.Model;

/// <summary>
/// The normalized intermediate representation of an OpenAPI document.
/// Emitters consume this and know nothing about OpenAPI.
/// </summary>
public sealed class ApiModel
{
    /// <summary>Root C# namespace for emitted code; models go in <c>{Namespace}.Models</c>.</summary>
    public string Namespace { get; init; } = "Generated";

    /// <summary>Base name for generated aggregate types, such as the <c>{ClientName}JsonContext</c>.</summary>
    public string ClientName { get; init; } = "Client";

    /// <summary>The spec's <c>info.title</c>, if any.</summary>
    public string? Title { get; init; }

    /// <summary>The spec's <c>info.version</c>, if any.</summary>
    public string? Version { get; init; }

    /// <summary>Hex SHA-256 of the spec bytes, recorded in <c>README.generated.md</c>.</summary>
    public string? SpecHash { get; init; }

    /// <summary>Every emitted schema, ordered by name.</summary>
    public IReadOnlyList<SchemaModel> Schemas { get; init; } = Array.Empty<SchemaModel>();

    /// <summary>Every emitted service (one per tag), ordered by name.</summary>
    public IReadOnlyList<ServiceModel> Services { get; init; } = Array.Empty<ServiceModel>();

    /// <summary>
    /// Non-fatal findings surfaced during parsing — e.g. "schema X is a non-discriminated oneOf
    /// and was downgraded to JsonElement". Callers can surface these in their build output.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
}
