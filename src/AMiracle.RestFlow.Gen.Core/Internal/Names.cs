using System.Globalization;
using System.Text;

namespace AMiracle.RestFlow.Gen.Core.Internal;

/// <summary>Name-shaping helpers: identifier cleanup, PascalCase / camelCase, reserved-word escape.</summary>
internal static class Names
{
    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract","as","base","bool","break","byte","case","catch","char","checked",
        "class","const","continue","decimal","default","delegate","do","double","else","enum",
        "event","explicit","extern","false","finally","fixed","float","for","foreach","goto",
        "if","implicit","in","int","interface","internal","is","lock","long","namespace",
        "new","null","object","operator","out","override","params","private","protected","public",
        "readonly","ref","return","sbyte","sealed","short","sizeof","stackalloc","static","string",
        "struct","switch","this","throw","true","try","typeof","uint","ulong","unchecked","unsafe",
        "ushort","using","virtual","void","volatile","while",
    };

    public static string Pascal(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "_";
        var parts = Split(input);
        var sb = new StringBuilder(input.Length);
        foreach (var p in parts) sb.Append(Capitalize(p));
        return EnsureIdentifier(sb.ToString());
    }

    public static string Camel(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "_";
        var parts = Split(input);
        if (parts.Count == 0) return "_";
        var sb = new StringBuilder(input.Length);
        sb.Append(parts[0].ToLower(CultureInfo.InvariantCulture));
        for (int i = 1; i < parts.Count; i++) sb.Append(Capitalize(parts[i]));
        return Escape(EnsureIdentifier(sb.ToString()));
    }

    public static string Escape(string identifier)
        => Keywords.Contains(identifier) ? "@" + identifier : identifier;

    private static IReadOnlyList<string> Split(string input)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        foreach (var ch in input)
        {
            if (ch == '_' || ch == '-' || ch == ' ' || ch == '.' || ch == '/' || ch == ':')
            {
                if (current.Length > 0) { parts.Add(current.ToString()); current.Clear(); }
            }
            else if (char.IsUpper(ch) && current.Length > 0 && char.IsLower(current[^1]))
            {
                parts.Add(current.ToString()); current.Clear(); current.Append(ch);
            }
            else
            {
                current.Append(ch);
            }
        }
        if (current.Length > 0) parts.Add(current.ToString());
        return parts;
    }

    private static string Capitalize(string s)
        => s.Length == 0 ? s : char.ToUpper(s[0], CultureInfo.InvariantCulture) + s[1..].ToLower(CultureInfo.InvariantCulture);

    private static string EnsureIdentifier(string s)
    {
        if (s.Length == 0) return "_";
        var sb = new StringBuilder(s.Length);
        if (!(char.IsLetter(s[0]) || s[0] == '_')) sb.Append('_');
        foreach (var ch in s) sb.Append(char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_');
        return sb.ToString();
    }
}
