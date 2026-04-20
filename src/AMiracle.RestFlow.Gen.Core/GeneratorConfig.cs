using System.Text.Json.Serialization;

namespace AMiracle.RestFlow.Gen.Core;

/// <summary>
/// Configuration for a single generation run. Deserialized from <c>restflow-gen.json</c>
/// by the CLI and/or constructed programmatically when embedding the generator.
/// </summary>
public sealed class GeneratorConfig
{
    /// <summary>Path to the OpenAPI document (local file path or URL).</summary>
    [JsonPropertyName("spec")]
    public string Spec { get; set; } = string.Empty;

    /// <summary>Output directory (created if missing). Existing files are overwritten.</summary>
    [JsonPropertyName("output")]
    public string Output { get; set; } = "Generated";

    /// <summary>Root C# namespace for emitted code.</summary>
    [JsonPropertyName("namespace")]
    public string Namespace { get; set; } = "Generated";

    /// <summary>Name of the aggregate client type (if emitted).</summary>
    [JsonPropertyName("clientName")]
    public string ClientName { get; set; } = "Client";

    /// <summary>Emit a source-generated <c>JsonSerializerContext</c> per namespace.</summary>
    [JsonPropertyName("jsonContext")]
    public bool JsonContext { get; set; } = true;

    /// <summary>Which field-mask formatter to wire up at the client level: <c>repeatedKey</c>, <c>commaSeparated</c>, or <c>bracketArray</c>.</summary>
    [JsonPropertyName("fieldMaskFormat")]
    public string FieldMaskFormat { get; set; } = "repeatedKey";

    /// <summary>Query-string key used by generated <c>FieldMask</c> parameters.</summary>
    [JsonPropertyName("fieldMaskKey")]
    public string FieldMaskKey { get; set; } = "fields";

    /// <summary>Rename rules for tags — maps spec-tag to desired interface base name (without the <c>I</c> prefix).</summary>
    [JsonPropertyName("tagRenames")]
    public IDictionary<string, string> TagRenames { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Type-mapping rules — maps spec schema name to a fully-qualified C# type (bypasses emission for that schema).</summary>
    [JsonPropertyName("typeMappings")]
    public IDictionary<string, string> TypeMappings { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Nullable handling: <c>from-spec</c> (default), <c>always</c>, or <c>never</c>.</summary>
    [JsonPropertyName("nullable")]
    public string Nullable { get; set; } = "from-spec";
}
