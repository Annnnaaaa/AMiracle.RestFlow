namespace AMiracle.RestFlow.Query;

/// <summary>
/// Serializes a set of query parameters into an appended query string fragment.
/// Implementations are stateless and thread-safe.
/// </summary>
public interface IQueryFormatter
{
    /// <summary>
    /// Append the query fragment for <paramref name="parameters"/> onto <paramref name="builder"/>.
    /// The caller passes in a builder that already holds the path portion of the URI;
    /// implementations must handle prefixing with <c>?</c> or <c>&amp;</c> themselves
    /// by inspecting <paramref name="hasExistingQuery"/>.
    /// </summary>
    void AppendQuery(System.Text.StringBuilder builder, IEnumerable<KeyValuePair<string, object?>> parameters, bool hasExistingQuery);
}
