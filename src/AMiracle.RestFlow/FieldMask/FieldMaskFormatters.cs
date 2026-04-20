using System.Text;

namespace AMiracle.RestFlow.FieldMask;

/// <summary>Built-in field-mask formatters.</summary>
public static class FieldMaskFormatters
{
    /// <summary>
    /// OpenAPI <c>style=form, explode=false</c> — a single key with comma-joined paths:
    /// <c>?fields=id,address.city</c>. RFC-style default for Google/GCP-like APIs.
    /// </summary>
    public static IFieldMaskFormatter CommaSeparated { get; } = new CommaSeparatedFormatter();

    /// <summary>
    /// OpenAPI <c>style=form, explode=true</c> — the key is repeated per path:
    /// <c>?fields=id&amp;fields=address.city</c>. Default for ASP.NET model binding.
    /// </summary>
    public static IFieldMaskFormatter RepeatedKey { get; } = new RepeatedKeyFormatter();

    /// <summary>
    /// Bracketed-index array — <c>?fields[]=id&amp;fields[]=address.city</c>.
    /// Common in PHP/Rails-style APIs.
    /// </summary>
    public static IFieldMaskFormatter BracketArray { get; } = new BracketArrayFormatter();

    private sealed class CommaSeparatedFormatter : IFieldMaskFormatter
    {
        public void Format(string key, IReadOnlyList<string> paths, IList<KeyValuePair<string, string>> target)
        {
            if (paths.Count == 0) return;
            var sb = new StringBuilder();
            for (int i = 0; i < paths.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(paths[i]);
            }
            target.Add(new KeyValuePair<string, string>(key, sb.ToString()));
        }
    }

    private sealed class RepeatedKeyFormatter : IFieldMaskFormatter
    {
        public void Format(string key, IReadOnlyList<string> paths, IList<KeyValuePair<string, string>> target)
        {
            for (int i = 0; i < paths.Count; i++)
            {
                target.Add(new KeyValuePair<string, string>(key, paths[i]));
            }
        }
    }

    private sealed class BracketArrayFormatter : IFieldMaskFormatter
    {
        public void Format(string key, IReadOnlyList<string> paths, IList<KeyValuePair<string, string>> target)
        {
            var bracketed = key + "[]";
            for (int i = 0; i < paths.Count; i++)
            {
                target.Add(new KeyValuePair<string, string>(bracketed, paths[i]));
            }
        }
    }
}
