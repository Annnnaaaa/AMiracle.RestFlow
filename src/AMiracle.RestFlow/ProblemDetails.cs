using System.Text.Json.Serialization;

namespace AMiracle.RestFlow;

/// <summary>
/// RFC 7807 Problem Details.
/// Mirrors the shape without taking a dependency on ASP.NET Core.
/// </summary>
public class ProblemDetails
{
    /// <summary>A URI reference that identifies the problem type.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    /// <summary>A short, human-readable summary of the problem type.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    /// <summary>The HTTP status code.</summary>
    [JsonPropertyName("status")]
    public int? Status { get; set; }

    /// <summary>A human-readable explanation specific to this occurrence.</summary>
    [JsonPropertyName("detail")]
    public string? Detail { get; set; }

    /// <summary>A URI reference that identifies the specific occurrence.</summary>
    [JsonPropertyName("instance")]
    public string? Instance { get; set; }

    /// <summary>Any additional members returned by the server.</summary>
    [JsonExtensionData]
    public IDictionary<string, object?> Extensions { get; set; } = new Dictionary<string, object?>();
}
