namespace AMiracle.RestFlow.FieldMask;

/// <summary>
/// Renders a <see cref="FieldMask{T}"/> into one or more query-string parameters.
/// Implementations control both the key name(s) and how multiple paths are joined.
/// </summary>
public interface IFieldMaskFormatter
{
    /// <summary>
    /// Append query parameters representing <paramref name="paths"/> as key/value pairs
    /// to <paramref name="target"/>. The formatter chooses the key (e.g. <c>"fields"</c>)
    /// and the joining strategy (comma-separated single key, repeated key, bracketed, …).
    /// </summary>
    void Format(string key, IReadOnlyList<string> paths, IList<KeyValuePair<string, string>> target);
}
