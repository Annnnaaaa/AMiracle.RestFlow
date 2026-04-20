using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace AMiracle.RestFlow.Benchmarks;

/// <summary>
/// In-memory HttpMessageHandler that returns a fixed 200 JSON payload for every request.
/// Shared across every benchmark so all client libraries are measured against the same transport.
/// </summary>
internal sealed class CannedHandler : HttpMessageHandler
{
    public const string JsonBody = """{"id":42,"name":"Kirby","status":"Available"}""";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var res = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonBody, System.Text.Encoding.UTF8, "application/json"),
        };
        return Task.FromResult(res);
    }
}

public sealed record Pet(long Id, string Name, string Status);
