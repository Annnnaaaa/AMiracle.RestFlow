namespace AMiracle.RestFlow.Testing;

/// <summary>
/// Captures every <see cref="HttpRequestMessage"/> that passes through a
/// <see cref="FakeHttpMessageHandler"/> — headers, URI, method, and a
/// string snapshot of the body — so tests can assert on what the client sent.
/// </summary>
public sealed class RequestRecorder
{
    private readonly List<RecordedRequest> _requests = new();

    /// <summary>All recorded requests, in dispatch order.</summary>
    public IReadOnlyList<RecordedRequest> Requests => _requests;

    /// <summary>The most recent recorded request, or <c>null</c> if none.</summary>
    public RecordedRequest? Last => _requests.Count == 0 ? null : _requests[^1];

    /// <summary>The number of captured requests.</summary>
    public int Count => _requests.Count;

    /// <summary>Remove all recorded requests.</summary>
    public void Clear() => _requests.Clear();

    internal async Task RecordAsync(HttpRequestMessage request, CancellationToken ct)
    {
        string? bodyText = null;
        byte[]? bodyBytes = null;
        if (request.Content is not null)
        {
            bodyBytes = await request.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            bodyText = System.Text.Encoding.UTF8.GetString(bodyBytes);

            // Replay the body so downstream handlers (or the real pipeline) can still read it.
            var replay = new ByteArrayContent(bodyBytes);
            foreach (var h in request.Content.Headers)
                replay.Headers.TryAddWithoutValidation(h.Key, h.Value);
            request.Content = replay;
        }

        var headers = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var h in request.Headers)
            headers[h.Key] = h.Value.ToArray();
        if (request.Content is not null)
            foreach (var h in request.Content.Headers)
                headers[h.Key] = h.Value.ToArray();

        _requests.Add(new RecordedRequest(
            request.Method,
            request.RequestUri,
            headers,
            bodyBytes,
            bodyText));
    }
}

/// <summary>A snapshot of an outgoing HTTP request captured by <see cref="RequestRecorder"/>.</summary>
public sealed class RecordedRequest
{
    internal RecordedRequest(
        HttpMethod method,
        Uri? uri,
        IReadOnlyDictionary<string, string[]> headers,
        byte[]? bodyBytes,
        string? bodyText)
    {
        Method = method;
        Uri = uri;
        Headers = headers;
        BodyBytes = bodyBytes;
        BodyText = bodyText;
    }

    /// <summary>HTTP method (GET, POST, …).</summary>
    public HttpMethod Method { get; }

    /// <summary>Full request URI (absolute or relative, as provided by the client).</summary>
    public Uri? Uri { get; }

    /// <summary>Combined request + content headers.</summary>
    public IReadOnlyDictionary<string, string[]> Headers { get; }

    /// <summary>Raw body bytes, or <c>null</c> if the request had no content.</summary>
    public byte[]? BodyBytes { get; }

    /// <summary>UTF-8 decoded body, or <c>null</c> if the request had no content.</summary>
    public string? BodyText { get; }

    /// <summary>Value of a header if present, joined with commas. Case-insensitive lookup.</summary>
    public string? GetHeader(string name)
        => Headers.TryGetValue(name, out var values) ? string.Join(",", values) : null;
}
