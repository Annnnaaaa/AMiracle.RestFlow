using System.Text.Json.Serialization;

namespace AMiracle.RestFlow.Json;

/// <summary>
/// Source-generated JSON context for types the core library serializes or deserializes
/// internally. Keeps error-path parsing AOT- and trim-safe.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(ValidationProblemDetails))]
internal partial class RestFlowJsonContext : JsonSerializerContext
{
}
