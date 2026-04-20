using System.Text.Json.Serialization;

namespace AMiracle.RestFlow;

/// <summary>
/// RFC 7807 problem details augmented with a per-field errors dictionary,
/// matching the ASP.NET Core validation shape.
/// </summary>
public sealed class ValidationProblemDetails : ProblemDetails
{
    /// <summary>
    /// Field name → one or more error messages.
    /// </summary>
    [JsonPropertyName("errors")]
    public IDictionary<string, string[]> Errors { get; set; } = new Dictionary<string, string[]>();
}
