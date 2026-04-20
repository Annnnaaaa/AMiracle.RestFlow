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
    public required string Name { get; init; }
    public required SchemaKind Kind { get; init; }
    public string? BaseName { get; init; }
    public string? Description { get; init; }

    // Record
    public IReadOnlyList<PropertyModel> Properties { get; init; } = Array.Empty<PropertyModel>();

    // Enum
    public IReadOnlyList<string> EnumValues { get; init; } = Array.Empty<string>();

    // Polymorphic
    public string? Discriminator { get; init; }
    public IReadOnlyDictionary<string, string> DerivedTypes { get; init; } = new Dictionary<string, string>();
}

/// <summary>A property on a <see cref="SchemaKind.Record"/>.</summary>
public sealed class PropertyModel
{
    public required string Name { get; init; }
    public required string JsonName { get; init; }
    public required TypeRef Type { get; init; }
    public bool IsRequired { get; init; }
    public string? Description { get; init; }
}
