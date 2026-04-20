using AMiracle.RestFlow.Gen.Core.Model;
using Microsoft.OpenApi.Models;

namespace AMiracle.RestFlow.Gen.Core.Internal;

/// <summary>Maps OpenAPI primitive (type,format) pairs to C# type names.</summary>
internal static class OpenApiTypeMap
{
    public static TypeRef Primitive(OpenApiSchema schema, bool nullable)
    {
        var name = (schema.Type, schema.Format) switch
        {
            ("integer", "int64") => "long",
            ("integer", _) => "int",
            ("number", "float") => "float",
            ("number", "decimal") => "decimal",
            ("number", _) => "double",
            ("boolean", _) => "bool",
            ("string", "date") => "DateOnly",
            ("string", "date-time") => "DateTimeOffset",
            ("string", "time") => "TimeOnly",
            ("string", "uuid") => "Guid",
            ("string", "byte") => "byte[]",
            ("string", "binary") => "byte[]",
            ("string", "uri") => "Uri",
            ("string", _) => "string",
            (null, _) => "object",
            _ => "object",
        };
        return TypeRef.Primitive(name, nullable);
    }
}
