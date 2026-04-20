using System.Collections;
using System.Text;
using AMiracle.RestFlow.Internal;

namespace AMiracle.RestFlow.Query;

/// <summary>
/// Serializes query parameters using the OpenAPI <c>form</c> style with <c>explode=true</c>:
/// scalars emit <c>name=value</c>, collections emit <c>name=v1&amp;name=v2</c>.
/// <c>null</c> values are skipped.
/// </summary>
public sealed class DefaultQueryFormatter : IQueryFormatter
{
    /// <summary>A shared default instance.</summary>
    public static readonly DefaultQueryFormatter Instance = new();

    /// <inheritdoc />
    public void AppendQuery(StringBuilder builder, IEnumerable<KeyValuePair<string, object?>> parameters, bool hasExistingQuery)
    {
        if (builder is null) throw new ArgumentNullException(nameof(builder));
        if (parameters is null) throw new ArgumentNullException(nameof(parameters));

        bool first = !hasExistingQuery;

        foreach (var kvp in parameters)
        {
            if (kvp.Value is null) continue;

            string key = Uri.EscapeDataString(kvp.Key);

            if (kvp.Value is string || kvp.Value is not IEnumerable enumerable)
            {
                AppendOne(builder, ref first, key, PathTemplate.FormatValue(kvp.Value));
            }
            else
            {
                foreach (var item in enumerable)
                {
                    if (item is null) continue;
                    AppendOne(builder, ref first, key, PathTemplate.FormatValue(item));
                }
            }
        }
    }

    private static void AppendOne(StringBuilder sb, ref bool first, string key, string value)
    {
        sb.Append(first ? '?' : '&');
        first = false;
        sb.Append(key).Append('=').Append(Uri.EscapeDataString(value));
    }
}
