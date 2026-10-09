using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using AMiracle.RestFlow.Internal;
using AMiracle.RestFlow.Json;

namespace AMiracle.RestFlow;

/// <summary>
/// Thin, fluent wrapper over <see cref="HttpClient"/>.
/// Construct one per logical API (registered via <c>AddRestFlow</c>) and share it.
/// </summary>
public class RestClient
{
    private readonly HttpClient _http;

    /// <summary>Configuration passed in at construction.</summary>
    public RestClientOptions Options { get; }

    /// <summary>Construct a client with an explicit <see cref="HttpClient"/> and options.</summary>
    public RestClient(HttpClient http, RestClientOptions? options = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        Options = options ?? new RestClientOptions();
        if (!string.IsNullOrWhiteSpace(Options.BaseAddress) && _http.BaseAddress is null)
            _http.BaseAddress = new Uri(Options.BaseAddress, UriKind.Absolute);
    }

    // ---------- Fluent entry point ----------

    /// <summary>Begin a fluent request for <paramref name="pathTemplate"/>.</summary>
    public ApiRequest Request(string pathTemplate) => new(this, pathTemplate);

    // ---------- Convenience verbs (throwing) ----------

    /// <summary>Perform a <c>GET</c> and deserialize the response.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public Task<T?> GetAsync<T>(string path, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).GetAsync<T>();

    /// <summary>Perform a <c>GET</c> with a query-parameter object and deserialize the response.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public Task<T?> GetAsync<T>(string path, object? query, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).WithQuery(query).GetAsync<T>();

    /// <summary>Perform a <c>POST</c> with a JSON body and deserialize the response.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public Task<TResponse?> PostAsync<TResponse>(string path, object? body, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).PostAsync<TResponse>(body);

    /// <summary>Perform a <c>POST</c> with no expected response body.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public Task PostAsync(string path, object? body, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).PostAsync(body);

    /// <summary>Perform a <c>PUT</c> with a JSON body and deserialize the response.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public Task<TResponse?> PutAsync<TResponse>(string path, object? body, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).PutAsync<TResponse>(body);

    /// <summary>Perform a <c>PUT</c> with no expected response body.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public Task PutAsync(string path, object? body, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).PutAsync(body);

    /// <summary>Perform a <c>PATCH</c> with no expected response body.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public Task PatchAsync(string path, object? body, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).PatchAsync(body);

    /// <summary>Perform a <c>PATCH</c> with a JSON body and deserialize the response.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public Task<TResponse?> PatchAsync<TResponse>(string path, object? body, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).PatchAsync<TResponse>(body);

    /// <summary>Perform a <c>DELETE</c>.</summary>
    public Task DeleteAsync(string path, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).DeleteAsync();

    /// <summary>Perform a <c>DELETE</c> and deserialize the response.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public Task<TResponse?> DeleteAsync<TResponse>(string path, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).DeleteAsync<TResponse>();

    /// <summary>Perform a <c>HEAD</c> and return the raw response for header inspection.</summary>
    public Task<HttpResponseMessage> HeadAsync(string path, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).HeadAsync();

    /// <summary>Perform an <c>OPTIONS</c> and return the raw response.</summary>
    public Task<HttpResponseMessage> OptionsAsync(string path, params (string Name, object? Value)[] pathParams)
        => Request(path).WithPath(pathParams).OptionsAsync();

    // ---------- Core send ----------

    /// <summary>
    /// Send <paramref name="request"/> and deserialize the response body using reflection-based JSON.
    /// </summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public async Task<T?> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            await ThrowApiExceptionAsync(response, cancellationToken).ConfigureAwait(false);

        return await DeserializeBodyAsync<T>(response, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Send <paramref name="request"/> and deserialize with the supplied <see cref="JsonTypeInfo{T}"/>.</summary>
    public async Task<T?> SendAsync<T>(HttpRequestMessage request, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken = default)
    {
        if (typeInfo is null) throw new ArgumentNullException(nameof(typeInfo));
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            await ThrowApiExceptionAsync(response, cancellationToken).ConfigureAwait(false);

        await using var stream = await OpenResponseBodyAsync(response, cancellationToken).ConfigureAwait(false);
        if (stream is null) return default;

        return await JsonSerializer.DeserializeAsync(stream, typeInfo, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Send <paramref name="request"/> expecting no response body.</summary>
    public async Task SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            await ThrowApiExceptionAsync(response, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Send <paramref name="request"/> and return the raw <see cref="HttpResponseMessage"/>.</summary>
    public Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
        => _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

    // ---------- Server-sent events ----------

    internal const string EventStreamMediaType = "text/event-stream";

    /// <summary>
    /// Send <paramref name="request"/> and read the response as a stream of raw events, yielding
    /// each one as it arrives.
    /// </summary>
    /// <remarks>
    /// Adds <c>Accept: text/event-stream</c> when the request carries no <c>Accept</c>. The request
    /// goes out when enumeration starts; a non-success status throws <see cref="ApiException"/>
    /// before the first event, and a success whose <c>Content-Type</c> is something other than
    /// <c>text/event-stream</c> throws <see cref="InvalidOperationException"/> rather than being
    /// parsed into nothing. Ending enumeration early releases the connection.
    /// </remarks>
    public async IAsyncEnumerable<ServerSentEvent<string>> StreamEventsAsync(
        HttpRequestMessage request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        if (request.Headers.Accept.Count == 0)
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(EventStreamMediaType));

        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            await ThrowApiExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        EnsureEventStream(response);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var e in SseParser.ParseAsync(stream, cancellationToken).ConfigureAwait(false))
            yield return e;
    }

    /// <summary>
    /// Send <paramref name="request"/> and read the response as a stream of events, deserializing
    /// each event's data with <paramref name="dataTypeInfo"/> (AOT-safe).
    /// </summary>
    public async IAsyncEnumerable<ServerSentEvent<T>> StreamEventsAsync<T>(
        HttpRequestMessage request,
        JsonTypeInfo<T> dataTypeInfo,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (dataTypeInfo is null) throw new ArgumentNullException(nameof(dataTypeInfo));

        await foreach (var e in StreamEventsAsync(request, cancellationToken).ConfigureAwait(false))
        {
            yield return new ServerSentEvent<T>(
                e.EventType,
                JsonSerializer.Deserialize(e.Data, dataTypeInfo)!,
                e.LastEventId,
                e.ReconnectionInterval);
        }
    }

    private static void EnsureEventStream(HttpResponseMessage response)
    {
        // Lenient on a missing Content-Type; strict on a wrong one. Parsed as SSE, a JSON or HTML
        // body has no field lines and would quietly produce an empty stream.
        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (mediaType is null || string.Equals(mediaType, EventStreamMediaType, StringComparison.OrdinalIgnoreCase))
            return;

        throw new InvalidOperationException(
            $"Expected a {EventStreamMediaType} response from {response.RequestMessage?.RequestUri} " +
            $"but the server returned {(int)response.StatusCode} with Content-Type '{mediaType}'.");
    }

    // ---------- Non-throwing variants ----------

    /// <summary>Non-throwing send returning <see cref="ApiResult{T}"/>.</summary>
    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    public async Task<ApiResult<T>> TrySendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var (problem, raw) = await ReadProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult<T>.Failure(response.StatusCode, problem, response.Headers, raw);
        }

        var value = await DeserializeBodyAsync<T>(response, cancellationToken).ConfigureAwait(false);
        return ApiResult<T>.Success(value, response.StatusCode, response.Headers);
    }

    /// <summary>Non-throwing send that deserializes with the supplied <see cref="JsonTypeInfo{T}"/> (AOT-safe).</summary>
    public async Task<ApiResult<T>> TrySendAsync<T>(HttpRequestMessage request, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken = default)
    {
        if (typeInfo is null) throw new ArgumentNullException(nameof(typeInfo));
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var (problem, raw) = await ReadProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult<T>.Failure(response.StatusCode, problem, response.Headers, raw);
        }

        T? value;
        await using (var stream = await OpenResponseBodyAsync(response, cancellationToken).ConfigureAwait(false))
        {
            value = stream is null
                ? default
                : await JsonSerializer.DeserializeAsync(stream, typeInfo, cancellationToken).ConfigureAwait(false);
        }
        return ApiResult<T>.Success(value, response.StatusCode, response.Headers);
    }

    /// <summary>Non-throwing void send.</summary>
    public async Task<ApiResult> TrySendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var (problem, raw) = await ReadProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult.Failure(response.StatusCode, problem, response.Headers, raw);
        }
        return ApiResult.Success(response.StatusCode, response.Headers);
    }

    // ---------- Helpers ----------

    [RequiresUnreferencedCode(ReflectionJsonCode)]
    [RequiresDynamicCode(ReflectionJsonCode)]
    private async Task<T?> DeserializeBodyAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await OpenResponseBodyAsync(response, cancellationToken).ConfigureAwait(false);
        if (stream is null) return default;

        return await JsonSerializer.DeserializeAsync<T>(stream, Options.JsonOptions, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Open the response body for deserialization, or return <c>null</c> when there is nothing to read.
    /// A chunked <c>200</c> with an empty body carries no <c>Content-Length</c>, and with
    /// <see cref="HttpCompletionOption.ResponseHeadersRead"/> the stream is not seekable — so the
    /// emptiness check has to be a real read.
    /// </summary>
    private static async ValueTask<Stream?> OpenResponseBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode is System.Net.HttpStatusCode.NoContent or System.Net.HttpStatusCode.ResetContent
            || response.Content.Headers.ContentLength == 0)
            return null;

        var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await PeekedStream.OpenIfNonEmptyAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    private async Task ThrowApiExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var (problem, raw) = await ReadProblemAsync(response, cancellationToken).ConfigureAwait(false);
        string message = problem.Detail ?? problem.Title ?? response.ReasonPhrase ?? $"HTTP {(int)response.StatusCode}";
        throw new ApiException(
            message: message,
            statusCode: response.StatusCode,
            reasonPhrase: response.ReasonPhrase,
            rawBody: raw,
            problem: problem,
            responseHeaders: response.Headers,
            requestUri: response.RequestMessage?.RequestUri,
            requestMethod: response.RequestMessage?.Method);
    }

    private static async Task<(ProblemDetails Problem, string? RawBody)> ReadProblemAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string raw = string.Empty;
        try
        {
            raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // ignored; body may be unreadable. Cancellation is not "unreadable" — let it through.
        }

        ProblemDetails problem;
        if (string.IsNullOrWhiteSpace(raw))
        {
            problem = new ProblemDetails
            {
                Status = (int)response.StatusCode,
                Title = response.ReasonPhrase,
            };
            return (problem, raw);
        }

        if (LooksLikeJsonObject(raw))
        {
            try
            {
                problem = ParseProblem(raw);
            }
            catch (JsonException)
            {
                problem = new ProblemDetails
                {
                    Status = (int)response.StatusCode,
                    Title = response.ReasonPhrase,
                    Detail = raw,
                };
            }
        }
        else
        {
            problem = new ProblemDetails
            {
                Status = (int)response.StatusCode,
                Title = response.ReasonPhrase,
                Detail = raw,
            };
        }

        problem.Status ??= (int)response.StatusCode;
        problem.Title ??= response.ReasonPhrase;
        return (problem, raw);
    }

    private static bool LooksLikeJsonObject(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) continue;
            return c == '{';
        }
        return false;
    }

    private static ProblemDetails ParseProblem(string raw)
        => IsValidationProblem(raw)
            ? JsonSerializer.Deserialize(raw, RestFlowJsonContext.Default.ValidationProblemDetails) ?? new ValidationProblemDetails()
            : JsonSerializer.Deserialize(raw, RestFlowJsonContext.Default.ProblemDetails) ?? new ProblemDetails();

    /// <summary>
    /// RFC 9457 validation problems carry an <c>errors</c> object at the root. Checking the root
    /// property rather than searching the text keeps a body whose <c>detail</c> merely mentions
    /// "errors" from being parsed as one.
    /// </summary>
    private static bool IsValidationProblem(string raw)
    {
        using var doc = JsonDocument.Parse(raw);
        return doc.RootElement.ValueKind == JsonValueKind.Object
            && doc.RootElement.TryGetProperty("errors", out var errors)
            && errors.ValueKind == JsonValueKind.Object;
    }

    private const string ReflectionJsonCode =
        "Reflective JSON (de)serialization. For AOT/trim, pass a JsonTypeInfo<T> overload or supply a source-generated context.";
}
