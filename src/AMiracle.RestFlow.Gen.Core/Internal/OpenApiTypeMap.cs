using AMiracle.RestFlow.Gen.Core.Model;
using Microsoft.OpenApi;

namespace AMiracle.RestFlow.Gen.Core.Internal;

/// <summary>Maps OpenAPI primitive (type,format) pairs to C# type names.</summary>
internal static class OpenApiTypeMap
{
    /// <param name="type">The schema's type with <see cref="JsonSchemaType.Null"/> already removed.</param>
    /// <param name="format">The schema's <c>format</c>, if any.</param>
    /// <param name="nullable">Whether the emitted reference is nullable.</param>
    public static TypeRef Primitive(JsonSchemaType? type, string? format, bool nullable)
    {
        var name = (type, format) switch
        {
            (JsonSchemaType.Integer, "int64") => "long",
            (JsonSchemaType.Integer, _) => "int",
            (JsonSchemaType.Number, "float") => "float",
            (JsonSchemaType.Number, "decimal") => "decimal",
            (JsonSchemaType.Number, _) => "double",
            (JsonSchemaType.Boolean, _) => "bool",
            (JsonSchemaType.String, "date") => "DateOnly",
            (JsonSchemaType.String, "date-time") => "DateTimeOffset",
            (JsonSchemaType.String, "time") => "TimeOnly",
            (JsonSchemaType.String, "uuid") => "Guid",
            (JsonSchemaType.String, "byte") => "byte[]",
            (JsonSchemaType.String, "binary") => "byte[]",
            (JsonSchemaType.String, "uri") => "Uri",
            (JsonSchemaType.String, _) => "string",
            _ => "object",
        };
        return TypeRef.Primitive(name, nullable);
    }
}
