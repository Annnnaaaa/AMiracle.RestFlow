using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace AMiracle.RestFlow.Internal;

/// <summary>
/// Parses and expands URI path templates of the form <c>api/orders/{id}/items/{itemId}</c>.
/// Tokens are URL-encoded with <see cref="Uri.EscapeDataString(string)"/>.
/// Parsed templates are cached per distinct template string.
/// </summary>
internal static class PathTemplate
{
    private static readonly ConcurrentDictionary<string, string[]> _tokenCache = new();

    /// <summary>
    /// Return the ordered set of token names referenced in <paramref name="template"/>.
    /// </summary>
    public static IReadOnlyList<string> GetTokenNames(string template)
        => _tokenCache.GetOrAdd(template ?? throw new ArgumentNullException(nameof(template)), ParseTokens);

    /// <summary>
    /// Expand <paramref name="template"/> using <paramref name="values"/>.
    /// Throws if a referenced token has no value.
    /// </summary>
    public static string Expand(string template, IReadOnlyDictionary<string, object?> values)
    {
        if (template is null) throw new ArgumentNullException(nameof(template));
        if (values is null) throw new ArgumentNullException(nameof(values));

        // Fast path: no tokens in the template.
        if (template.IndexOf('{') < 0)
            return template;

        var sb = new StringBuilder(template.Length + 16);
        int i = 0;
        while (i < template.Length)
        {
            char c = template[i];
            if (c == '{')
            {
                int end = template.IndexOf('}', i + 1);
                if (end < 0)
                    throw new FormatException($"Unterminated token at position {i} in path template '{template}'.");

                string name = template.Substring(i + 1, end - i - 1);
                if (name.Length == 0)
                    throw new FormatException($"Empty token at position {i} in path template '{template}'.");

                if (!values.TryGetValue(name, out var val) || val is null)
                    throw new InvalidOperationException($"Path template '{template}' requires value for token '{name}'.");

                sb.Append(Uri.EscapeDataString(FormatValue(val)));
                i = end + 1;
            }
            else
            {
                sb.Append(c);
                i++;
            }
        }
        return sb.ToString();
    }

    private static string[] ParseTokens(string template)
    {
        var result = new List<string>();
        int i = 0;
        while (i < template.Length)
        {
            if (template[i] == '{')
            {
                int end = template.IndexOf('}', i + 1);
                if (end < 0)
                    throw new FormatException($"Unterminated token at position {i} in path template '{template}'.");
                string name = template.Substring(i + 1, end - i - 1);
                if (name.Length == 0)
                    throw new FormatException($"Empty token at position {i} in path template '{template}'.");
                result.Add(name);
                i = end + 1;
            }
            else
            {
                i++;
            }
        }
        return result.ToArray();
    }

    internal static string FormatValue(object value) => value switch
    {
        string s => s,
        bool b => b ? "true" : "false",
        DateTime dt => dt.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset dto => dto.ToString("O", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("O", CultureInfo.InvariantCulture),
        TimeOnly t => t.ToString("O", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
}
