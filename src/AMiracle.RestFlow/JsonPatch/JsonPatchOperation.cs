using System.Text.Json;
using System.Text.Json.Serialization;

namespace AMiracle.RestFlow.Patches;

/// <summary>
/// A single RFC 6902 JSON Patch operation.
/// Serializes as <c>{"op":"...","path":"...","from":"...","value":...}</c>.
/// </summary>
/// <remarks>
/// <c>add</c>, <c>replace</c> and <c>test</c> always carry a <c>value</c> member — a <c>null</c>
/// <see cref="Value"/> is written as JSON <c>null</c>, which is how you set a field to null.
/// Other operations omit <c>value</c> unless one was supplied.
/// </remarks>
[JsonConverter(typeof(JsonPatchOperationConverter))]
public sealed class JsonPatchOperation
{
    /// <summary>Operation name: <c>add</c>, <c>remove</c>, <c>replace</c>, <c>move</c>, <c>copy</c>, <c>test</c>.</summary>
    public string Op { get; }

    /// <summary>JSON Pointer (RFC 6901) target path.</summary>
    public string Path { get; }

    /// <summary>Source path for <c>move</c>/<c>copy</c>; <c>null</c> otherwise.</summary>
    public string? From { get; }

    /// <summary>Value for <c>add</c>/<c>replace</c>/<c>test</c>; <c>null</c> otherwise.</summary>
    public object? Value { get; }

    /// <summary>Raw constructor. Prefer the static factories on <see cref="JsonPatch"/>.</summary>
    public JsonPatchOperation(string op, string path, object? value = null, string? from = null)
    {
        Op = op ?? throw new ArgumentNullException(nameof(op));
        Path = path ?? throw new ArgumentNullException(nameof(path));
        Value = value;
        From = from;
    }

    /// <summary>Whether RFC 6902 requires a <c>value</c> member for <paramref name="op"/>.</summary>
    internal static bool RequiresValue(string op) => op is "add" or "replace" or "test";
}

/// <summary>
/// Writes <see cref="JsonPatchOperation"/> per RFC 6902: <c>value</c> is always present for the
/// operations that require it, even when null. Values are serialized through the active
/// <see cref="JsonSerializerOptions"/>' resolver, so under AOT their types must be in your context.
/// </summary>
internal sealed class JsonPatchOperationConverter : JsonConverter<JsonPatchOperation>
{
    public override JsonPatchOperation Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("A JSON Patch operation must be a JSON object.");

        string? op = null, path = null, from = null;
        object? value = null;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var name = reader.GetString();
            reader.Read();
            switch (name)
            {
                case "op": op = reader.GetString(); break;
                case "path": path = reader.GetString(); break;
                case "from": from = reader.GetString(); break;
                case "value": value = JsonElement.ParseValue(ref reader); break;
                default: reader.Skip(); break;
            }
        }

        return new JsonPatchOperation(
            op ?? throw new JsonException("A JSON Patch operation needs an \"op\" member."),
            path ?? throw new JsonException("A JSON Patch operation needs a \"path\" member."),
            value,
            from);
    }

    public override void Write(Utf8JsonWriter writer, JsonPatchOperation value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("op", value.Op);
        writer.WriteString("path", value.Path);
        if (value.From is not null)
            writer.WriteString("from", value.From);

        if (value.Value is not null)
        {
            writer.WritePropertyName("value");
            JsonSerializer.Serialize(writer, value.Value, options.GetTypeInfo(value.Value.GetType()));
        }
        else if (JsonPatchOperation.RequiresValue(value.Op))
        {
            writer.WriteNull("value");
        }

        writer.WriteEndObject();
    }
}
