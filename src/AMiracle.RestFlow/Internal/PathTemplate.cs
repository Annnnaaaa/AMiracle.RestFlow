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
    /// <summary>One piece of a parsed template: either literal text or a <c>{token}</c> name.</summary>
    private readonly record struct Segment(string Text, bool IsToken);

    private static readonly ConcurrentDictionary<string, Segment[]> _cache = new();

    /// <summary>
    /// Return the ordered set of token names referenced in <paramref name="template"/>.
    /// </summary>
    public static IReadOnlyList<string> GetTokenNames(string template)
    {
        if (template is null) throw new ArgumentNullException(nameof(template));

        var names = new List<string>();
        foreach (var segment in Parse(template))
            if (segment.IsToken)
                names.Add(segment.Text);
        return names;
    }

    /// <summary>
    /// Expand <paramref name="template"/> using <paramref name="values"/>.
    /// Throws if a referenced token has no value.
    /// </summary>
    public static string Expand(string template, IReadOnlyDictionary<string, object?> values)
    {
        if (template is null) throw new ArgumentNullException(nameof(template));
        if (values is null) throw new ArgumentNullException(nameof(values));

        // Fast path: no tokens in the template, so nothing to parse or cache.
        if (template.IndexOf('{') < 0)
            return template;

        var segments = Parse(template);

        var sb = new StringBuilder(template.Length + 16);
        foreach (var segment in segments)
        {
            if (!segment.IsToken)
            {
                sb.Append(segment.Text);
                continue;
            }

            if (!values.TryGetValue(segment.Text, out var val) || val is null)
                throw new InvalidOperationException($"Path template '{template}' requires value for token '{segment.Text}'.");

            sb.Append(Uri.EscapeDataString(FormatValue(val)));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Split a template into literal/token segments, memoized per template string. A malformed
    /// template throws before anything is cached, so the next call sees the same error.
    /// </summary>
    private static Segment[] Parse(string template) => _cache.GetOrAdd(template, static t =>
    {
        var result = new List<Segment>();
        int i = 0, literalStart = 0;
        while (i < t.Length)
        {
            if (t[i] != '{')
            {
                i++;
                continue;
            }

            int end = t.IndexOf('}', i + 1);
            if (end < 0)
                throw new FormatException($"Unterminated token at position {i} in path template '{t}'.");

            string name = t.Substring(i + 1, end - i - 1);
            if (name.Length == 0)
                throw new FormatException($"Empty token at position {i} in path template '{t}'.");

            if (i > literalStart)
                result.Add(new Segment(t[literalStart..i], IsToken: false));
            result.Add(new Segment(name, IsToken: true));

            i = end + 1;
            literalStart = i;
        }

        if (literalStart < t.Length)
            result.Add(new Segment(t[literalStart..], IsToken: false));

        return result.ToArray();
    });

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
