using System.Text;

namespace AMiracle.RestFlow.Gen.Core.Internal;

/// <summary>Minimal indented-text writer tailored for emitting C#.</summary>
internal sealed class CodeWriter
{
    private readonly StringBuilder _sb = new();
    private int _indent;
    private bool _atLineStart = true;

    public void Indent() => _indent++;
    public void Outdent() => _indent = Math.Max(0, _indent - 1);

    public void Write(string text)
    {
        if (text.Length == 0) return;
        if (_atLineStart) { _sb.Append(' ', _indent * 4); _atLineStart = false; }
        _sb.Append(text);
    }

    public void WriteLine() { _sb.Append('\n'); _atLineStart = true; }
    public void WriteLine(string text) { Write(text); WriteLine(); }

    public void WriteBlock(Action body)
    {
        WriteLine("{");
        Indent();
        body();
        Outdent();
        WriteLine("}");
    }

    public void WriteXmlDoc(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        foreach (var line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            WriteLine("/// " + line.Trim());
    }

    public override string ToString() => _sb.ToString();
}
