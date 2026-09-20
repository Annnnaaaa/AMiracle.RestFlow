using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace AMiracle.RestFlow.Tests;

/// <summary>
/// Builds responses that behave like a real chunked one read with
/// <see cref="HttpCompletionOption.ResponseHeadersRead"/>: no <c>Content-Length</c> header and a
/// stream that cannot be seeked. Plain <see cref="ByteArrayContent"/> and
/// <see cref="StringContent"/> hide both of those, so a guard that only looks at
/// <c>ContentLength</c> or <c>Stream.Length</c> passes against them while failing in production.
/// </summary>
internal static class ChunkedResponse
{
    public static HttpResponseMessage Create(HttpStatusCode status, string body, string contentType = "application/json")
    {
        var res = new HttpResponseMessage(status)
        {
            Content = new StreamContent(new NonSeekableStream(Encoding.UTF8.GetBytes(body))),
        };
        res.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        res.Content.Headers.ContentLength = null;
        return res;
    }

    private sealed class NonSeekableStream(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public override bool CanSeek => false;
    }
}
