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

    /// <summary>
    /// Type names that the <c>using</c> directives in every emitted file already bring into scope.
    /// A schema called <c>String</c> or <c>Object</c> would otherwise produce a record whose every
    /// reference site is ambiguous with the <c>System</c> one (CS0104). Not exhaustive — it covers
    /// the names a real spec plausibly uses.
    /// </summary>
    private static readonly HashSet<string> ImportedTypeNames = new(StringComparer.Ordinal)
    {
        // System
        "Object", "String", "Boolean", "Byte", "SByte", "Char", "Int16", "Int32", "Int64",
        "UInt16", "UInt32", "UInt64", "Single", "Double", "Decimal", "DateTime", "DateOnly",
        "TimeOnly", "DateTimeOffset", "TimeSpan", "Guid", "Uri", "Type", "Array", "Exception",
        "Attribute", "Enum", "Delegate", "Action", "Func", "Convert", "Math", "Random", "Version",
        "Range", "Index", "Span", "Memory", "Tuple", "Nullable", "Lazy", "Environment", "Console",
        "EventArgs", "EventHandler", "Predicate", "Comparison", "Activator", "Buffer", "Progress",
        // System.Collections.Generic
        "List", "Dictionary", "HashSet", "Queue", "Stack", "LinkedList", "SortedList", "SortedSet",
        "SortedDictionary", "KeyValuePair", "Comparer", "EqualityComparer", "IEnumerable",
        "ICollection", "IList", "IDictionary", "ISet", "IReadOnlyList", "IReadOnlyDictionary",
        "IReadOnlyCollection", "IComparer", "IEqualityComparer",
        // System.Threading / System.Threading.Tasks
        "CancellationToken", "CancellationTokenSource", "Timer", "Task", "ValueTask",
        "TaskCompletionSource", "Parallel",
        // System.Net.Http
        "HttpClient", "HttpMethod", "HttpContent", "HttpRequestMessage", "HttpResponseMessage",
        "StringContent", "ByteArrayContent", "StreamContent", "MultipartContent",
        "MultipartFormDataContent", "FormUrlEncodedContent", "DelegatingHandler", "HttpMessageHandler",
        // AMiracle.RestFlow / AMiracle.RestFlow.FieldMask
        "RestClient", "RestClientOptions", "ApiRequest", "ApiResult", "ApiException",
        "ProblemDetails", "ValidationProblemDetails", "FieldMask", "FieldMaskFormatters",
        "IFieldMaskFormatter",
    };

    /// <summary>
    /// PascalCase a schema name for use as an emitted type, stepping around names the generated
    /// files' <c>using</c> directives already occupy. Deterministic, so declaration and reference
    /// sites always agree.
    /// </summary>
    public static string TypeName(string input)
    {
        var name = Pascal(input);
        return ImportedTypeNames.Contains(name) ? name + "Model" : name;
    }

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

    /// <summary>A C# string literal for <paramref name="value"/>, quotes included.</summary>
    public static string Literal(string value)
        => "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    public static string Escape(string identifier)
        => Keywords.Contains(identifier) ? "@" + identifier : identifier;

    private static IReadOnlyList<string> Split(string input)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        for (int i = 0; i < input.Length; i++)
        {
            char ch = input[i];
            if (ch == '_' || ch == '-' || ch == ' ' || ch == '.' || ch == '/' || ch == ':')
            {
                if (current.Length > 0) { parts.Add(current.ToString()); current.Clear(); }
            }
            else if (char.IsUpper(ch) && current.Length > 0 && IsWordBoundary(input, i, current[^1]))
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

    /// <summary>
    /// Decide whether the upper-case character at <paramref name="index"/> starts a new word.
    /// Two cases: the usual camelCase hump after a lower-case letter or digit, and the end of an
    /// acronym run — the <c>S</c> in <c>HTTPServer</c>, which is upper-case but followed by a
    /// lower-case letter, and so belongs to the next word rather than the acronym.
    /// </summary>
    private static bool IsWordBoundary(string input, int index, char previous)
        => char.IsLower(previous)
        || char.IsDigit(previous)
        || (index + 1 < input.Length && char.IsLower(input[index + 1]));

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
