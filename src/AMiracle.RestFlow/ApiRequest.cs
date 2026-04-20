using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using AMiracle.RestFlow.FieldMask;
using AMiracle.RestFlow.Internal;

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

    /// <summary>Create a copy of this request for reuse.</summary>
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

    /// <summary>Send as <c>GET</c>, deserializing with the supplied <see cref="JsonTypeInfo{T}"/> (AOT-safe).</summary>
    public Task<T?> GetAsync<T>(JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken = default)
        => _client.SendAsync(BuildMessage(HttpMethod.Get), typeInfo, cancellationToken);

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

    /// <summary>Send as <paramref name="method"/> and deserialize the response body.</summary>
    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    public Task<TResponse?> SendAsync<TResponse>(HttpMethod method, object? body = null, CancellationToken cancellationToken = default)
        => _client.SendAsync<TResponse>(BuildMessage(method, body), cancellationToken);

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

    // ---------- Building ----------

    internal HttpRequestMessage BuildMessage(HttpMethod method)
        => BuildCore(method, null, serializeBody: false, mediaType: null);

    [RequiresUnreferencedCode(SendReqCode)]
    [RequiresDynamicCode(SendReqCode)]
    internal HttpRequestMessage BuildMessage(HttpMethod method, object? body)
        => BuildCore(method, body, serializeBody: body is not null, mediaType: MediaTypeForMethod(method));

    internal static string MediaTypeForMethod(HttpMethod method)
        => method == HttpMethod.Patch ? "application/merge-patch+json" : "application/json";

    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode",
        Justification = "SerializeJsonUnsafe is only reached when serializeBody is true, which callers only set from the attributed BuildMessage(method, body) overload.")]
    [UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode",
        Justification = "Same as above; guarded by serializeBody flag gated on attributed callers.")]
    private HttpRequestMessage BuildCore(HttpMethod method, object? body, bool serializeBody, string? mediaType)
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

        if (_bodyContent is not null)
        {
            req.Content = _bodyContent;
        }
        else if (serializeBody && body is not null)
        {
            req.Content = SerializeJsonUnsafe(body, _client.Options.JsonOptions, mediaType ?? "application/json");
        }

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
    {
        byte[] utf8 = JsonSerializer.SerializeToUtf8Bytes(body, body.GetType(), options);
        var content = new ByteArrayContent(utf8);
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType) { CharSet = "utf-8" };
        return content;
    }

    private const string SendReqCode =
        "Reflective JSON (de)serialization. For AOT/trim, use overloads that accept JsonTypeInfo.";
}
