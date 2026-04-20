using System.Net;
using System.Net.Http.Headers;

namespace AMiracle.RestFlow;

/// <summary>
/// Thrown by <see cref="RestClient"/> convenience methods when a response is unsuccessful.
/// Carries the status, headers, raw body, and parsed <see cref="ProblemDetails"/> if available.
/// </summary>
public class ApiException : Exception
{
    /// <summary>HTTP status code from the failing response.</summary>
    public HttpStatusCode StatusCode { get; }

    /// <summary>HTTP reason phrase, if any.</summary>
    public string? ReasonPhrase { get; }

    /// <summary>Raw response body as a string (best-effort; may be empty for binary responses).</summary>
    public string? RawBody { get; }

    /// <summary>Parsed problem-details payload, if the response body was RFC 7807 JSON.</summary>
    public ProblemDetails? Problem { get; }

    /// <summary>Response headers.</summary>
    public HttpResponseHeaders? ResponseHeaders { get; }

    /// <summary>The original request URI (best-effort).</summary>
    public Uri? RequestUri { get; }

    /// <summary>The original HTTP method.</summary>
    public HttpMethod? RequestMethod { get; }

    /// <summary>
    /// Construct an <see cref="ApiException"/>. The <paramref name="message"/> is typically derived from
    /// <see cref="ProblemDetails.Title"/>/<see cref="ProblemDetails.Detail"/> when available, or falls back
    /// to the reason phrase and status code.
    /// </summary>
    public ApiException(
        string message,
        HttpStatusCode statusCode,
        string? reasonPhrase = null,
        string? rawBody = null,
        ProblemDetails? problem = null,
        HttpResponseHeaders? responseHeaders = null,
        Uri? requestUri = null,
        HttpMethod? requestMethod = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        ReasonPhrase = reasonPhrase;
        RawBody = rawBody;
        Problem = problem;
        ResponseHeaders = responseHeaders;
        RequestUri = requestUri;
        RequestMethod = requestMethod;
    }
}
