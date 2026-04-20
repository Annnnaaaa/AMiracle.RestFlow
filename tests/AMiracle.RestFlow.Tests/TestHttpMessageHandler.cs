using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace AMiracle.RestFlow.Tests;

/// <summary>
/// In-memory <see cref="HttpMessageHandler"/> that captures the last request and
/// returns a preconfigured response (or invokes a user handler).
/// </summary>
internal sealed class TestHttpMessageHandler : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];
    public HttpRequestMessage? LastRequest => Requests.LastOrDefault();
    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Responder { get; set; }

    public string ResponseBody { get; set; } = string.Empty;
    public string ResponseContentType { get; set; } = "application/json";
    public HttpStatusCode ResponseStatus { get; set; } = HttpStatusCode.OK;

    /// <summary>
    /// A queue of responses; each request dequeues one. When empty, the single-response
    /// properties (<see cref="ResponseStatus"/>, <see cref="ResponseBody"/>) are used.
    /// </summary>
    public Queue<(HttpStatusCode Status, string Body, string ContentType)> ResponseQueue { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Buffer any request content so we can inspect it after the send completes.
        if (request.Content is not null)
        {
            var bytes = await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            var replay = new ByteArrayContent(bytes);
            foreach (var h in request.Content.Headers)
                replay.Headers.TryAddWithoutValidation(h.Key, h.Value);
            request.Content = replay;
        }

        // Clone the request so tests can inspect it even after the pipeline disposes it.
        Requests.Add(await CloneAsync(request, cancellationToken).ConfigureAwait(false));

        if (Responder is not null)
            return await Responder(request, cancellationToken).ConfigureAwait(false);

        if (ResponseQueue.TryDequeue(out var next))
            return Build(next.Status, next.Body, next.ContentType);

        return Build(ResponseStatus, ResponseBody, ResponseContentType);
    }

    private static HttpResponseMessage Build(HttpStatusCode status, string body, string contentType)
    {
        var res = new HttpResponseMessage(status);
        if (body.Length > 0)
        {
            res.Content = new StringContent(body, Encoding.UTF8);
            res.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        }
        else
        {
            res.Content = new ByteArrayContent([]);
        }
        return res;
    }

    private static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage req, CancellationToken ct)
    {
        var clone = new HttpRequestMessage(req.Method, req.RequestUri);
        foreach (var h in req.Headers) clone.Headers.TryAddWithoutValidation(h.Key, h.Value);
        if (req.Content is not null)
        {
            var bytes = await req.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            clone.Content = new ByteArrayContent(bytes);
            foreach (var h in req.Content.Headers) clone.Content.Headers.TryAddWithoutValidation(h.Key, h.Value);
        }
        return clone;
    }
}
