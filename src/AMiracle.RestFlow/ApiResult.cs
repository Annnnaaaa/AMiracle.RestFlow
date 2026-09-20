using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;

namespace AMiracle.RestFlow;

/// <summary>
/// Non-throwing outcome of a request that returns no body.
/// </summary>
public readonly record struct ApiResult
{
    /// <summary>Status code of the response.</summary>
    public HttpStatusCode StatusCode { get; }

    /// <summary>Response headers, if available.</summary>
    public HttpResponseHeaders? Headers { get; }

    /// <summary>Populated when the response was unsuccessful.</summary>
    public ProblemDetails? Problem { get; }

    /// <summary>Raw response body if captured for diagnostics.</summary>
    public string? RawBody { get; }

    /// <summary><c>true</c> when the response status indicated success.</summary>
    [MemberNotNullWhen(false, nameof(Problem))]
    public bool IsSuccess => Problem is null && (int)StatusCode is >= 200 and < 300;

    private ApiResult(HttpStatusCode statusCode, HttpResponseHeaders? headers, ProblemDetails? problem, string? rawBody)
    {
        StatusCode = statusCode;
        Headers = headers;
        Problem = problem;
        RawBody = rawBody;
    }

    /// <summary>Create a successful result.</summary>
    public static ApiResult Success(HttpStatusCode statusCode, HttpResponseHeaders? headers = null)
        => new(statusCode, headers, null, null);

    /// <summary>Create a failed result.</summary>
    public static ApiResult Failure(HttpStatusCode statusCode, ProblemDetails problem, HttpResponseHeaders? headers = null, string? rawBody = null)
        => new(statusCode, headers, problem, rawBody);
}

/// <summary>
/// Non-throwing outcome of a request that returns a typed body.
/// </summary>
public readonly record struct ApiResult<T>
{
    /// <summary>Status code of the response.</summary>
    public HttpStatusCode StatusCode { get; }

    /// <summary>Response headers, if available.</summary>
    public HttpResponseHeaders? Headers { get; }

    /// <summary>Populated when the response was successful.</summary>
    public T? Value { get; }

    /// <summary>Populated when the response was unsuccessful.</summary>
    public ProblemDetails? Problem { get; }

    /// <summary>Raw response body if captured for diagnostics.</summary>
    public string? RawBody { get; }

    /// <summary><c>true</c> when the response status indicated success.</summary>
    [MemberNotNullWhen(false, nameof(Problem))]
    public bool IsSuccess => Problem is null && (int)StatusCode is >= 200 and < 300;

    private ApiResult(HttpStatusCode statusCode, HttpResponseHeaders? headers, T? value, ProblemDetails? problem, string? rawBody)
    {
        StatusCode = statusCode;
        Headers = headers;
        Value = value;
        Problem = problem;
        RawBody = rawBody;
    }

    /// <summary>Create a successful result.</summary>
    public static ApiResult<T> Success(T? value, HttpStatusCode statusCode, HttpResponseHeaders? headers = null)
        => new(statusCode, headers, value, null, null);

    /// <summary>Create a failed result.</summary>
    public static ApiResult<T> Failure(HttpStatusCode statusCode, ProblemDetails problem, HttpResponseHeaders? headers = null, string? rawBody = null)
        => new(statusCode, headers, default, problem, rawBody);
}
