using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using AMiracle.RestFlow.FieldMask;
using AMiracle.RestFlow.Internal;
using AMiracle.RestFlow.Patches;

namespace AMiracle.RestFlow;

/// <summary>
/// Fluent builder for a single HTTP request.
/// Not thread-safe: build, dispatch, discard. For reusable templates call <see cref="Clone"/>.
/// </summary>
public sealed class ApiRequest
{
    private readonly RestClient _client;
    private readonly string _pathTemplate;
    private Dictionary<string, object?>? _pathValues;
    private List<KeyValuePair<string, object?>>? _queryParams;
    private Dictionary<string, string>? _headers;
    private HttpContent? _bodyContent;

    internal ApiRequest(RestClient client, string pathTemplate)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _pathTemplate = pathTemplate ?? throw new ArgumentNullException(nameof(pathTemplate));
    }

    private ApiRequest(
        RestClient client,
        string pathTemplate,
        Dictionary<string, object?>? pathValues,
        List<KeyValuePair<string, object?>>? queryParams,
        Dictionary<string, string>? headers,
        HttpContent? bodyContent)
    {
        _client = client;
        _pathTemplate = pathTemplate;
        _pathValues = pathValues is null ? null : new Dictionary<string, object?>(pathValues);
        _queryParams = queryParams is null ? null : new List<KeyValuePair<string, object?>>(queryParams);
        _headers = headers is null ? null : new Dictionary<string, string>(headers, StringComparer.OrdinalIgnoreCase);
        _bodyContent = bodyContent;
    }

    /// <summary>
    /// Create a copy of this request for reuse. Path values, query parameters and headers are
    /// copied; the body is not duplicated.
    /// </summary>
    /// <remarks>
    /// A JSON body is not part of a request's state at all — it is passed to the send verb and
    /// serialized there — so a clone never carries one and each clone supplies its own. A body set
    /// with <see cref="WithContent"/> is shared by reference: the same <see cref="HttpContent"/>
    /// instance goes out on every clone, which is fine for a re-readable content type such as
    /// <see cref="ByteArrayContent"/> or <see cref="StringContent"/>, but a one-shot
    /// <see cref="StreamContent"/> will be empty on the second send. Call
    /// <see cref="WithContent"/> on each clone when the body is single-use.
    /// </remarks>
    public ApiRequest Clone() => new(_client, _pathTemplate, _pathValues, _queryParams, _headers, _bodyContent);

    /// <summary>Set a path token value (e.g. <c>{id}</c>).</summary>
    public ApiRequest WithPath(string name, object? value)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        _pathValues ??= new Dictionary<string, object?>(StringComparer.Ordinal);
        _pathValues[name] = value;
        return this;
    }

    /// <summary>Set multiple path token values at once.</summary>
    public ApiRequest WithPath(params (string Name, object? Value)[] values)
    {
        if (values is null) return this;
        foreach (var (name, value) in values)
            WithPath(name, value);
        return this;
    }

    /// <summary>Append a single query parameter. Pass a collection value to emit repeated keys.</summary>
    public ApiRequest WithQuery(string name, object? value)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        _queryParams ??= [];
        _queryParams.Add(new KeyValuePair<string, object?>(name, value));
        return this;
    }

    /// <summary>
    /// Append an anonymous or strongly-typed object's properties as query parameters.
    /// Uses the configured JSON property naming (respects <see cref="System.Text.Json.Serialization.JsonPropertyNameAttribute"/>).
    /// </summary>
    [RequiresUnreferencedCode("Reads properties reflectively via JsonTypeInfo. Supply a source-generated JsonSerializerContext for AOT/trim safety.")]
    [RequiresDynamicCode("Reads properties reflectively via JsonTypeInfo. Supply a source-generated JsonSerializerContext for AOT/trim safety.")]
    public ApiRequest WithQuery(object? queryObject)
    {
        if (queryObject is null) return this;
        _queryParams ??= [];
        var opts = _client.Options.JsonOptions;
        var typeInfo = opts.GetTypeInfo(queryObject.GetType());
        foreach (var prop in typeInfo.Properties)
        {
            var val = prop.Get?.Invoke(queryObject);
            if (val is null) continue;
            _queryParams.Add(new KeyValuePair<string, object?>(prop.Name, val));
        }
        return this;
    }

    /// <summary>
    /// Attach a <see cref="FieldMask{T}"/> as a query parameter, using the configured
    /// <see cref="RestClientOptions.FieldMaskFormatter"/> and <see cref="RestClientOptions.DefaultFieldMaskKey"/>
    /// unless overridden.
    /// </summary>
    /// <param name="mask">Paths to include. No-ops for an empty or null mask.</param>
    /// <param name="key">Override for the query key (default is the options' <c>DefaultFieldMaskKey</c>).</param>
    /// <param name="formatter">Override for the formatter (default is the options' <c>FieldMaskFormatter</c>).</param>
    public ApiRequest WithFieldMask<TMask>(FieldMask<TMask> mask, string? key = null, IFieldMaskFormatter? formatter = null)
    {
        if (mask is null || mask.IsEmpty) return this;
        var opts = _client.Options;
        var usedKey = key ?? opts.DefaultFieldMaskKey;
        var usedFormatter = formatter ?? opts.FieldMaskFormatter;

        var buffer = new List<KeyValuePair<string, string>>(mask.Count);
        usedFormatter.Format(usedKey, mask.Paths, buffer);

        _queryParams ??= [];
        foreach (var kvp in buffer)
            _queryParams.Add(new KeyValuePair<string, object?>(kvp.Key, kvp.Value));

        return this;
    }

    /// <summary>Set a header on this request.</summary>
    public ApiRequest WithHeader(string name, string value)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        _headers ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _headers[name] = value;
        return this;
    }

    /// <summary>
    /// Set a header from a non-string value, formatted like path and query values: invariant
    /// culture, <c>true</c>/<c>false</c>, ISO 8601 dates. A collection is joined with commas (the
    /// OpenAPI <c>simple</c> style), skipping <c>null</c> items. A <c>null</c> value adds nothing.
    /// </summary>
    public ApiRequest WithHeader(string name, object? value)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        if (value is null) return this;
        return WithHeader(name, value switch
        {
            string s => s,
            System.Collections.IEnumerable items => string.Join(",", items.Cast<object?>().Where(i => i is not null).Select(i => PathTemplate.FormatValue(i!))),
            _ => PathTemplate.FormatValue(value),
        });
    }

    /// <summary>Supply a preformatted <see cref="HttpContent"/> body, bypassing JSON serialization.</summary>
    public ApiRequest WithContent(HttpContent content)
    {
        _bodyContent = content ?? throw new ArgumentNullException(nameof(content));
        return this;
    }

    // ---------- Send verbs ----------

    /// <summary>Send as <c>GET</c> and deserialize the response body.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<T?> GetAsync<T>(CancellationToken cancellationToken = default)
        => _client.SendAsync<T>(BuildMessage(HttpMethod.Get), cancellationToken);

    /// <summary>Send as <c>GET</c> with no expected response body.</summary>
    public Task GetAsync(CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Get), cancellationToken);

    /// <summary>Send as <c>GET</c>, deserializing with the supplied <see cref="JsonTypeInfo{T}"/> (AOT-safe).</summary>
    public Task<T?> GetAsync<T>(JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Get), typeInfo, cancellationToken);

    /// <summary>Send as <c>POST</c> with no request body and no expected response body.</summary>
    public Task PostAsync(CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Post), cancellationToken);

    /// <summary>Send as <c>PUT</c> with no request body and no expected response body.</summary>
    public Task PutAsync(CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Put), cancellationToken);

    /// <summary>Send as <c>PATCH</c> with no request body and no expected response body.</summary>
    public Task PatchAsync(CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Patch), cancellationToken);

    /// <summary>Send as <c>POST</c> with no request body and deserialize the response.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> PostAsync<TResponse>(CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(HttpMethod.Post), cancellationToken);

    /// <summary>Send as <c>PUT</c> with no request body and deserialize the response.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> PutAsync<TResponse>(CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(HttpMethod.Put), cancellationToken);

    /// <summary>Send as <c>PATCH</c> with no request body and deserialize the response.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> PatchAsync<TResponse>(CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(HttpMethod.Patch), cancellationToken);

    /// <summary>Send as <c>POST</c> with a JSON-serialized body and deserialize the response.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> PostAsync<TResponse>(object? body, CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(HttpMethod.Post, body), cancellationToken);

    /// <summary>Send as <c>POST</c> with no expected response body.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task PostAsync(object? body, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Post, body), cancellationToken);

    /// <summary>Send as <c>PUT</c> with a JSON-serialized body and deserialize the response.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> PutAsync<TResponse>(object? body, CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(HttpMethod.Put, body), cancellationToken);

    /// <summary>Send as <c>PUT</c> with no expected response body.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task PutAsync(object? body, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Put, body), cancellationToken);

    /// <summary>Send as <c>PATCH</c> with no expected response body.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task PatchAsync(object? body, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Patch, body), cancellationToken);

    /// <summary>Send as <c>PATCH</c> and deserialize the response body.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> PatchAsync<TResponse>(object? body, CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(HttpMethod.Patch, body), cancellationToken);

    /// <summary>Send as <c>DELETE</c>.</summary>
    public Task DeleteAsync(CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Delete), cancellationToken);

    /// <summary>Send as <c>DELETE</c> and deserialize the response body.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> DeleteAsync<TResponse>(CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(HttpMethod.Delete), cancellationToken);

    /// <summary>Send as <c>HEAD</c> and return the raw response for header inspection.</summary>
    public Task<HttpResponseMessage> HeadAsync(CancellationToken cancellationToken = default)
        => _client.SendRawAsync(BuildMessage(HttpMethod.Head), cancellationToken);

    /// <summary>Send as <c>OPTIONS</c> and return the raw response.</summary>
    public Task<HttpResponseMessage> OptionsAsync(CancellationToken cancellationToken = default)
        => _client.SendRawAsync(BuildMessage(HttpMethod.Options), cancellationToken);

    /// <summary>Send as <c>DELETE</c> with a JSON-serialized body.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task DeleteAsync(object? body, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Delete, body), cancellationToken);

    /// <summary>Send as <c>DELETE</c> with a JSON-serialized body and deserialize the response.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> DeleteAsync<TResponse>(object? body, CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(HttpMethod.Delete, body), cancellationToken);

    /// <summary>Send as <paramref name="method"/> and deserialize the response body.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> SendAsync<TResponse>(HttpMethod method, object? body = null, CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(method, body), cancellationToken);

    /// <summary>Send as <paramref name="method"/> with a JSON-serialized body and no expected response.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task SendAsync(HttpMethod method, object? body, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(method, body), cancellationToken);

    /// <summary>Send as <paramref name="method"/> with no request or response body.</summary>
    public Task SendAsync(HttpMethod method, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(method), cancellationToken);

    // ---------- AOT-safe verbs (JsonTypeInfo) ----------

    /// <summary>Send as <c>POST</c> with a typed body and typed response (AOT-safe).</summary>
    public Task<TResponse?> PostAsync<TBody, TResponse>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Post, body, bodyTypeInfo), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>POST</c> with a typed body and no expected response body (AOT-safe).</summary>
    public Task PostAsync<TBody>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Post, body, bodyTypeInfo), cancellationToken);

    /// <summary>Send as <c>POST</c> with no request body, deserializing the response (AOT-safe).</summary>
    public Task<TResponse?> PostAsync<TResponse>(JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Post), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>PUT</c> with a typed body and typed response (AOT-safe).</summary>
    public Task<TResponse?> PutAsync<TBody, TResponse>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Put, body, bodyTypeInfo), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>PUT</c> with a typed body and no expected response body (AOT-safe).</summary>
    public Task PutAsync<TBody>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Put, body, bodyTypeInfo), cancellationToken);

    /// <summary>Send as <c>PUT</c> with no request body, deserializing the response (AOT-safe).</summary>
    public Task<TResponse?> PutAsync<TResponse>(JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Put), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>PATCH</c> with a typed body and typed response (AOT-safe).</summary>
    public Task<TResponse?> PatchAsync<TBody, TResponse>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Patch, body, bodyTypeInfo), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>PATCH</c> with a typed body and no expected response body (AOT-safe).</summary>
    public Task PatchAsync<TBody>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Patch, body, bodyTypeInfo), cancellationToken);

    /// <summary>Send as <c>PATCH</c> with no request body, deserializing the response (AOT-safe).</summary>
    public Task<TResponse?> PatchAsync<TResponse>(JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Patch), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>DELETE</c>, deserializing the response (AOT-safe).</summary>
    public Task<TResponse?> DeleteAsync<TResponse>(JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Delete), responseTypeInfo, cancellationToken);

    /// <summary>Send as <paramref name="method"/> with a typed body and typed response (AOT-safe).</summary>
    public Task<TResponse?> SendAsync<TBody, TResponse>(HttpMethod method, TBody body, JsonTypeInfo<TBody> bodyTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(method, body, bodyTypeInfo), responseTypeInfo, cancellationToken);

    /// <summary>Send as <paramref name="method"/> with a typed body and no expected response body (AOT-safe).</summary>
    public Task SendAsync<TBody>(HttpMethod method, TBody body, JsonTypeInfo<TBody> bodyTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(method, body, bodyTypeInfo), cancellationToken);

    /// <summary>Send as <paramref name="method"/> with no request body, deserializing the response (AOT-safe).</summary>
    public Task<TResponse?> SendAsync<TResponse>(HttpMethod method, JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(method), responseTypeInfo, cancellationToken);

    // ---------- Server-sent events ----------

    /// <summary>
    /// Send as <c>GET</c> and read the response as a stream of <c>text/event-stream</c> events,
    /// yielding each one as it arrives.
    /// </summary>
    /// <remarks>
    /// The request goes out when enumeration starts. A non-success status throws
    /// <see cref="ApiException"/> before the first event; a success that is not an event stream
    /// throws <see cref="InvalidOperationException"/>. Stopping early (<c>break</c>, cancellation)
    /// releases the connection.
    /// </remarks>
    public IAsyncEnumerable<ServerSentEvent<string>> StreamEventsAsync(CancellationToken cancellationToken = default)
        => _client.StreamEventsAsync(ForEventStream(BuildMessage(HttpMethod.Get)), cancellationToken);

    /// <summary>
    /// Send as <c>GET</c> and read the response as a stream of events, deserializing each event's
    /// data with <paramref name="dataTypeInfo"/> (AOT-safe).
    /// </summary>
    /// <remarks>
    /// Every event must carry JSON of that shape; a stream that mixes payloads or ends with a
    /// non-JSON sentinel such as <c>[DONE]</c> should use <see cref="StreamEventsAsync(CancellationToken)"/>
    /// and deserialize per event.
    /// </remarks>
    public IAsyncEnumerable<ServerSentEvent<T>> StreamEventsAsync<T>(JsonTypeInfo<T> dataTypeInfo, CancellationToken cancellationToken = default)
        => _client.StreamEventsAsync(ForEventStream(BuildMessage(HttpMethod.Get)), dataTypeInfo, cancellationToken);

    /// <summary>
    /// Send as <paramref name="method"/> with a typed body and read the response as a stream of
    /// raw events — the shape of most "send a prompt, stream the reply" APIs.
    /// </summary>
    public IAsyncEnumerable<ServerSentEvent<string>> StreamEventsAsync<TBody>(HttpMethod method, TBody body, JsonTypeInfo<TBody> bodyTypeInfo, CancellationToken cancellationToken = default)
        => _client.StreamEventsAsync(ForEventStream(BuildMessage(method, body, bodyTypeInfo)), cancellationToken);

    /// <summary>
    /// Send as <paramref name="method"/> with a typed body and read the response as a stream of
    /// events, deserializing each event's data with <paramref name="dataTypeInfo"/> (AOT-safe).
    /// </summary>
    public IAsyncEnumerable<ServerSentEvent<T>> StreamEventsAsync<TBody, T>(HttpMethod method, TBody body, JsonTypeInfo<TBody> bodyTypeInfo, JsonTypeInfo<T> dataTypeInfo, CancellationToken cancellationToken = default)
        => _client.StreamEventsAsync(ForEventStream(BuildMessage(method, body, bodyTypeInfo)), dataTypeInfo, cancellationToken);

    /// <summary>
    /// A client-wide default <c>Accept</c> (typically <c>application/json</c>) is meant for ordinary
    /// calls; a stream asks for <c>text/event-stream</c> unless this request set <c>Accept</c> itself.
    /// </summary>
    private HttpRequestMessage ForEventStream(HttpRequestMessage message)
    {
        if (_headers is null || !_headers.ContainsKey("Accept"))
        {
            message.Headers.Accept.Clear();
            message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(RestClient.EventStreamMediaType));
        }
        return message;
    }

    // ---------- Non-throwing variants ----------

    /// <summary>Send as <c>GET</c> returning an <see cref="ApiResult{T}"/>.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<ApiResult<T>> TryGetAsync<T>(CancellationToken cancellationToken = default)
        => _client.TrySendAsync<T>(BuildMessage(HttpMethod.Get), cancellationToken);

    /// <summary>Send as <c>POST</c> with a body returning an <see cref="ApiResult{T}"/>.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<ApiResult<TResponse>> TryPostAsync<TResponse>(object? body, CancellationToken cancellationToken = default)
        => _client.TrySendAsync<TResponse>(BuildMessage(HttpMethod.Post, body), cancellationToken);

    /// <summary>Send as <c>GET</c> returning an <see cref="ApiResult{T}"/>, deserialized via <paramref name="responseTypeInfo"/> (AOT-safe).</summary>
    public Task<ApiResult<T>> TryGetAsync<T>(JsonTypeInfo<T> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.TrySendAsync(BuildMessage(HttpMethod.Get), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>POST</c> with a typed body returning an <see cref="ApiResult{T}"/> (AOT-safe).</summary>
    public Task<ApiResult<TResponse>> TryPostAsync<TBody, TResponse>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.TrySendAsync(BuildMessage(HttpMethod.Post, body, bodyTypeInfo), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>PUT</c> with a typed body returning an <see cref="ApiResult{T}"/> (AOT-safe).</summary>
    public Task<ApiResult<TResponse>> TryPutAsync<TBody, TResponse>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.TrySendAsync(BuildMessage(HttpMethod.Put, body, bodyTypeInfo), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>PATCH</c> with a typed body returning an <see cref="ApiResult{T}"/> (AOT-safe).</summary>
    public Task<ApiResult<TResponse>> TryPatchAsync<TBody, TResponse>(TBody body, JsonTypeInfo<TBody> bodyTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo, CancellationToken cancellationToken = default)
        => _client.TrySendAsync(BuildMessage(HttpMethod.Patch, body, bodyTypeInfo), responseTypeInfo, cancellationToken);

    /// <summary>Send as <c>DELETE</c> returning an <see cref="ApiResult"/>.</summary>
    public Task<ApiResult> TryDeleteAsync(CancellationToken cancellationToken = default)
        => _client.TrySendAsync(BuildMessage(HttpMethod.Delete), cancellationToken);

    // ---------- Building ----------

    internal HttpRequestMessage BuildMessage(HttpMethod method)
        => BuildCore(method, null);

    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    internal HttpRequestMessage BuildMessage(HttpMethod method, object? body)
        => BuildCore(method, body is null ? null : SerializeJsonUnsafe(body, _client.Options.JsonOptions, MediaTypeFor(method, body)));

    internal HttpRequestMessage BuildMessage<TBody>(HttpMethod method, TBody body, JsonTypeInfo<TBody> bodyTypeInfo)
    {
        if (bodyTypeInfo is null) throw new ArgumentNullException(nameof(bodyTypeInfo));
        return BuildCore(method, SerializeJson(body, bodyTypeInfo, MediaTypeFor(method, body)));
    }

    /// <summary>
    /// Content type for a serialized body: <c>application/json-patch+json</c> (RFC 6902) for a
    /// <see cref="JsonPatch"/>, <see cref="RestClientOptions.PatchMediaType"/> for any other
    /// <c>PATCH</c> body, and <c>application/json</c> otherwise.
    /// </summary>
    private string MediaTypeFor(HttpMethod method, object? body)
        => body is JsonPatch ? "application/json-patch+json"
         : method == HttpMethod.Patch ? _client.Options.PatchMediaType
         : "application/json";

    private HttpRequestMessage BuildCore(HttpMethod method, HttpContent? jsonContent)
    {
        string uri = BuildRequestUri();
        var req = new HttpRequestMessage(method, uri);

        foreach (var kvp in _client.Options.DefaultHeaders)
        {
            if (_headers is not null && _headers.ContainsKey(kvp.Key)) continue; // let per-request override win
            req.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);
        }
        if (_headers is not null)
            foreach (var kvp in _headers)
                req.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);

        // An explicit WithContent body always wins over a serialized one.
        req.Content = _bodyContent ?? jsonContent;

        return req;
    }

    internal string BuildRequestUri()
    {
        var expanded = _pathValues is null
            ? _pathTemplate
            : PathTemplate.Expand(_pathTemplate, _pathValues);

        if (_queryParams is null || _queryParams.Count == 0)
            return expanded;

        var sb = new StringBuilder(expanded);
        bool hasExisting = expanded.Contains('?', StringComparison.Ordinal);
        _client.Options.QueryFormatter.AppendQuery(sb, _queryParams, hasExisting);
        return sb.ToString();
    }

    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    private static HttpContent SerializeJsonUnsafe(object body, JsonSerializerOptions options, string mediaType)
        => JsonContent(JsonSerializer.SerializeToUtf8Bytes(body, body.GetType(), options), mediaType);

    private static HttpContent SerializeJson<TBody>(TBody body, JsonTypeInfo<TBody> typeInfo, string mediaType)
        => JsonContent(JsonSerializer.SerializeToUtf8Bytes(body, typeInfo), mediaType);

    private static HttpContent JsonContent(byte[] utf8, string mediaType)
    {
        var content = new ByteArrayContent(utf8);
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType) { CharSet = "utf-8" };
        return content;
    }

    private const string SendReqCode =
        "Reflective JSON (de)serialization. For AOT/trim, use overloads that accept JsonTypeInfo.";
}
