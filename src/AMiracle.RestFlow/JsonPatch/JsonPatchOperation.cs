using System.Text.Json.Serialization;

namespace AMiracle.RestFlow.Patches;

/// <summary>
/// A single RFC 6902 JSON Patch operation.
/// Serializes as <c>{"op":"...","path":"...","value":...,"from":"..."}</c>.
/// </summary>
public sealed class JsonPatchOperation
{
    /// <summary>Operation name: <c>add</c>, <c>remove</c>, <c>replace</c>, <c>move</c>, <c>copy</c>, <c>test</c>.</summary>
    [JsonPropertyName("op")]
    public string Op { get; }

    /// <summary>JSON Pointer (RFC 6901) target path.</summary>
    [JsonPropertyName("path")]
    public string Path { get; }

    /// <summary>Source path for <c>move</c>/<c>copy</c>; <c>null</c> otherwise.</summary>
    [JsonPropertyName("from")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? From { get; }

    /// <summary>Value for <c>add</c>/<c>replace</c>/<c>test</c>; <c>null</c> otherwise.</summary>
    [JsonPropertyName("value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Value { get; }

    /// <summary>Raw constructor. Prefer the static factories on <see cref="JsonPatch"/>.</summary>
    public JsonPatchOperation(string op, string path, object? value = null, string? from = null)
    {
        Op = op ?? throw new ArgumentNullException(nameof(op));
        Path = path ?? throw new ArgumentNullException(nameof(path));
        Value = value;
        From = from;
    }
}
