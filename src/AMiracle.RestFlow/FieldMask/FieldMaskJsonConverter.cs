using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AMiracle.RestFlow.FieldMask;

/// <summary>
/// Serializes <see cref="FieldMask{T}"/> as a JSON array of path strings
/// (<c>["Id","Customer.Name"]</c>) when used as a property on a request body.
/// Deserializes the same shape back into a <see cref="FieldMask{T}"/>.
/// </summary>
/// <remarks>
/// Register on your <see cref="JsonSerializerOptions"/>:
/// <code>options.Converters.Add(new FieldMaskJsonConverterFactory());</code>
/// For Google/protobuf-style single comma-separated string representation, supply your own converter.
/// </remarks>
public sealed class FieldMaskJsonConverterFactory : JsonConverterFactory
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
        => typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(FieldMask<>);

    /// <inheritdoc />
    [UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode",
        Justification = "Converter instance is constructed once per closed generic; callers opt in by registering this factory.")]
    [UnconditionalSuppressMessage("Trimming", "IL2055:UnrecognizedReflectionPattern",
        Justification = "MakeGenericType is the standard pattern for JsonConverterFactory and is documented as requiring dynamic code.")]
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var itemType = typeToConvert.GetGenericArguments()[0];
        var converterType = typeof(FieldMaskJsonConverter<>).MakeGenericType(itemType);
        return (JsonConverter)Activator.CreateInstance(converterType)!;
    }
}

/// <summary>Strongly-typed converter for a specific <see cref="FieldMask{T}"/>.</summary>
public sealed class FieldMaskJsonConverter<T>
    : JsonConverter<FieldMask<T>>
{
    /// <inheritdoc />
    public override FieldMask<T>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException($"Expected JSON array for FieldMask<{typeof(T).Name}>, got {reader.TokenType}.");

        var mask = FieldMask<T>.Create();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray) return mask;
            if (reader.TokenType != JsonTokenType.String)
                throw new JsonException($"FieldMask entries must be strings, got {reader.TokenType}.");
            var path = reader.GetString();
            if (!string.IsNullOrWhiteSpace(path)) mask.Include(path!);
        }
        throw new JsonException("Unterminated JSON array in FieldMask.");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, FieldMask<T> value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }
        writer.WriteStartArray();
        foreach (var path in value.Paths)
        {
            writer.WriteStringValue(path);
        }
        writer.WriteEndArray();
    }
}
