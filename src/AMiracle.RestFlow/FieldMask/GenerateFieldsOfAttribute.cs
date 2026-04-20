namespace AMiracle.RestFlow.FieldMask;

/// <summary>
/// Mark a record or class so that the AMiracle.RestFlow.Gen.FieldMask source generator emits a
/// strongly-typed <c>FieldsOf.{TypeName}</c> helper exposing <see cref="string"/> constants for
/// every property. Constants carry the JSON wire name (taken from
/// <see cref="System.Text.Json.Serialization.JsonPropertyNameAttribute"/> if present) so a
/// consumer can build a <c>FieldMask&lt;T&gt;</c> without any expression-tree reflection — which
/// is the AOT-friendly path.
/// </summary>
/// <example>
/// <code>
/// [GenerateFieldsOf]
/// public record Pet(long Id, string Name);
///
/// // consumer
/// var mask = FieldMask&lt;Pet&gt;.Create()
///     .Include(FieldsOf.Pet.Name);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class GenerateFieldsOfAttribute : Attribute
{
}
