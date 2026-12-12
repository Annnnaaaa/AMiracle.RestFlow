namespace AMiracle.RestFlow.Gen.Core.Model;

/// <summary>Emitted C# kind for a schema.</summary>
public enum SchemaKind
{
    /// <summary>A plain DTO — emitted as a <c>record</c>.</summary>
    Record,
    /// <summary>A polymorphic base — emitted as an abstract record with <c>[JsonDerivedType]</c> subtypes.</summary>
    Polymorphic,
    /// <summary>A string enum — emitted as a C# <c>enum</c> with <c>[JsonConverter(typeof(JsonStringEnumConverter))]</c>.</summary>
    Enum,
}

/// <summary>A single schema from the OpenAPI document, normalized to the IR.</summary>
public sealed class SchemaModel
{
    /// <summary>C# type name the schema is emitted as.</summary>
    public required string Name { get; init; }

    /// <summary>What kind of C# type the schema becomes.</summary>
    public required SchemaKind Kind { get; init; }

    /// <summary>Base record name when the schema composes a single parent through <c>allOf</c>.</summary>
    public string? BaseName { get; init; }

    /// <summary>The schema's <c>description</c>, emitted as an XML doc comment.</summary>
    public string? Description { get; init; }

    /// <summary>Properties of a <see cref="SchemaKind.Record"/> or <see cref="SchemaKind.Polymorphic"/> base.</summary>
    public IReadOnlyList<PropertyModel> Properties { get; init; } = Array.Empty<PropertyModel>();

    /// <summary>Wire values of an <see cref="SchemaKind.Enum"/>, in spec order.</summary>
    public IReadOnlyList<string> EnumValues { get; init; } = Array.Empty<string>();

    /// <summary>JSON property that carries the type discriminator of a <see cref="SchemaKind.Polymorphic"/> base.</summary>
    public string? Discriminator { get; init; }

    /// <summary>Discriminator value → derived C# type name.</summary>
    public IReadOnlyDictionary<string, string> DerivedTypes { get; init; } = new Dictionary<string, string>();
}

/// <summary>A property on a <see cref="SchemaKind.Record"/>.</summary>
public sealed class PropertyModel
{
    /// <summary>C# property name (PascalCase).</summary>
    public required string Name { get; init; }

    /// <summary>JSON wire name, emitted as <c>[JsonPropertyName]</c>.</summary>
    public required string JsonName { get; init; }

    /// <summary>The property's C# type.</summary>
    public required TypeRef Type { get; init; }

    /// <summary>Listed in the schema's <c>required</c> array; emitted with the <c>required</c> modifier.</summary>
    public bool IsRequired { get; init; }

    /// <summary>The property's <c>description</c>, emitted as an XML doc comment.</summary>
    public string? Description { get; init; }
}
