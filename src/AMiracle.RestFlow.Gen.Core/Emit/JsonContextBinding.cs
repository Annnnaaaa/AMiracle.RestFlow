using System.Globalization;
using System.Text;
using AMiracle.RestFlow.Gen.Core.Internal;
using AMiracle.RestFlow.Gen.Core.Model;

namespace AMiracle.RestFlow.Gen.Core.Emit;

/// <summary>
/// The contract shared by <see cref="JsonContextEmitter"/> (which declares the
/// <c>[JsonSerializable]</c> registrations) and <see cref="ServiceEmitter"/> (which calls
/// <c>Ctx.Default.Foo</c> at every operation site). Both must agree on the property name
/// System.Text.Json will generate, so the mapping is computed once and handed to both —
/// and pinned with an explicit <c>TypeInfoPropertyName</c> rather than relying on STJ's
/// implicit naming of closed generics.
/// </summary>
internal sealed class JsonContextBinding
{
    private readonly Dictionary<string, string> _properties;

    private JsonContextBinding(string className, Dictionary<string, string> properties)
    {
        ClassName = className;
        _properties = properties;
    }

    /// <summary>Name of the generated <c>JsonSerializerContext</c> class.</summary>
    public string ClassName { get; }

    /// <summary>Registered types in emission order, each with its pinned property name.</summary>
    public IEnumerable<KeyValuePair<string, string>> Registrations => _properties;

    /// <summary>Build the binding for <paramref name="model"/>.</summary>
    public static JsonContextBinding Create(ApiModel model, GeneratorConfig config)
    {
        var className = Names.Pascal(config.ClientName) + "JsonContext";
        var types = CollectTypes(model);

        var properties = new Dictionary<string, string>(StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in types)
        {
            var name = PropertyName(type);
            // Two distinct registrations can flatten to the same identifier (e.g. a schema
            // literally named "IReadOnlyListPet"). Disambiguate deterministically.
            if (used.Contains(name))
            {
                int n = 2;
                while (used.Contains(name + n.ToString(CultureInfo.InvariantCulture))) n++;
                name += n.ToString(CultureInfo.InvariantCulture);
            }
            used.Add(name);
            properties[type] = name;
        }

        return new JsonContextBinding(className, properties);
    }

    /// <summary>
    /// The <c>Ctx.Default.Foo</c> accessor for <paramref name="type"/>, or <c>null</c> when the
    /// type is not registered (callers fall back to the reflection-based overloads).
    /// </summary>
    public string? Accessor(TypeRef? type)
    {
        if (type is null) return null;
        return _properties.TryGetValue(RegisteredType(type), out var prop)
            ? $"{ClassName}.Default.{prop}"
            : null;
    }

    /// <summary>The non-nullable C# rendering that a context registers for <paramref name="type"/>.</summary>
    public static string RegisteredType(TypeRef type)
    {
        var rendered = type.ToCSharp();
        return rendered.EndsWith("?", StringComparison.Ordinal) ? rendered[..^1] : rendered;
    }

    /// <summary>Flatten a C# type expression into the identifier STJ will expose it under.</summary>
    private static string PropertyName(string renderedType)
    {
        var sb = new StringBuilder(renderedType.Length);
        foreach (var ch in renderedType)
            if (char.IsLetterOrDigit(ch))
                sb.Append(ch);

        if (sb.Length == 0) return "_";
        sb[0] = char.ToUpperInvariant(sb[0]);
        if (char.IsDigit(sb[0])) sb.Insert(0, '_');
        return sb.ToString();
    }

    private static List<string> CollectTypes(ApiModel model)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var s in model.Schemas)
        {
            if (s.Kind == SchemaKind.Enum) continue;
            set.Add(s.Name);
        }

        foreach (var svc in model.Services)
        {
            foreach (var op in svc.Operations)
            {
                // HEAD/OPTIONS never deserialize a body, so their declared response type is not
                // a serialization site and must not drag a registration in on its own.
                if (!ServiceEmitter.IsRawResponseVerb(op.HttpMethod) && op.ResponseType is { } rt)
                    set.Add(RegisteredType(rt));
                if (op.Body is not null)
                    set.Add(RegisteredType(op.Body.Type));
            }
        }

        return set.ToList();
    }
}
