namespace AMiracle.RestFlow.Gen.Core.Model;

/// <summary>
/// A type reference in the IR — primitive, named schema, or a one-level-deep container
/// (array/dictionary). Nullability is tracked independently so emitters can place
/// <c>?</c> on the correct level.
/// </summary>
public sealed class TypeRef
{
    /// <summary>C# keyword or type name (e.g. <c>string</c>, <c>int</c>, <c>Order</c>).</summary>
    public required string Name { get; init; }

    /// <summary>True if this reference carries a nullable annotation.</summary>
    public bool IsNullable { get; init; }

    /// <summary>True if this is <c>IReadOnlyList&lt;T&gt;</c> / <c>List&lt;T&gt;</c>. <see cref="ItemType"/> is required when true.</summary>
    public bool IsArray { get; init; }

    /// <summary>True if this is <c>IReadOnlyDictionary&lt;string,T&gt;</c>. <see cref="ItemType"/> is required when true.</summary>
    public bool IsDictionary { get; init; }

    /// <summary>Element type for array/dictionary containers.</summary>
    public TypeRef? ItemType { get; init; }

    /// <summary>True when <see cref="Name"/> refers to a schema emitted by this generator.</summary>
    public bool IsSchemaRef { get; init; }

    /// <summary>Render this reference as a C# type expression (e.g. <c>IReadOnlyList&lt;Order&gt;?</c>).</summary>
    public string ToCSharp()
    {
        var core = this switch
        {
            { IsArray: true, ItemType: { } item } => $"IReadOnlyList<{item.ToCSharp()}>",
            { IsDictionary: true, ItemType: { } item } => $"IReadOnlyDictionary<string, {item.ToCSharp()}>",
            _ => Name,
        };
        return IsNullable ? core + "?" : core;
    }

    /// <summary>A built-in C# type such as <c>string</c> or <c>long</c>.</summary>
    public static TypeRef Primitive(string name, bool nullable = false) => new() { Name = name, IsNullable = nullable };
    /// <summary>A reference to an emitted schema type.</summary>
    public static TypeRef Schema(string name, bool nullable = false) => new() { Name = name, IsNullable = nullable, IsSchemaRef = true };
    /// <summary>A list of <paramref name="item"/>, emitted as <c>IReadOnlyList&lt;T&gt;</c>.</summary>
    public static TypeRef Array(TypeRef item, bool nullable = false) => new() { Name = "Array", IsArray = true, ItemType = item, IsNullable = nullable };
    /// <summary>A string-keyed map of <paramref name="item"/>, emitted as <c>IReadOnlyDictionary&lt;string, T&gt;</c>.</summary>
    public static TypeRef Dictionary(TypeRef item, bool nullable = false) => new() { Name = "Dictionary", IsDictionary = true, ItemType = item, IsNullable = nullable };
}
