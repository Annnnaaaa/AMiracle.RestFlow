using System.Net;
using AMiracle.RestFlow.Auth;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

public class AuthenticationHandlerTests
{
    private sealed class CountingTokenProvider : ITokenProvider
    {
        public int GetCount { get; private set; }
        public int InvalidateCount { get; private set; }
        public string Token { get; set; } = "first";

        public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken = default)
        {
            GetCount++;
            return new ValueTask<string>(Token);
        }

        public ValueTask InvalidateAsync(CancellationToken cancellationToken = default)
        {
            InvalidateCount++;
            Token = "second";
            return default;
        }
    }

    [Fact]
    public async Task Attaches_bearer_token_on_every_request()
    {
        var provider = new CountingTokenProvider();
        var inner = new TestHttpMessageHandler();
        var auth = new AuthenticationHandler(provider) { InnerHandler = inner };
        var http = new HttpClient(auth) { BaseAddress = new Uri("https://api.example.com/") };

        await http.GetAsync("x");

        inner.LastRequest!.Headers.Authorization!.Scheme.Should().Be("Bearer");
        inner.LastRequest.Headers.Authorization.Parameter.Should().Be("first");
        provider.GetCount.Should().Be(1);
    }

    [Fact]
    public async Task Invalidates_and_retries_once_on_401()
    {
        var provider = new CountingTokenProvider();
        var inner = new TestHttpMessageHandler();
        inner.ResponseQueue.Enqueue((HttpStatusCode.Unauthorized, "", "text/plain"));
        inner.ResponseQueue.Enqueue((HttpStatusCode.OK, "ok", "text/plain"));

        var auth = new AuthenticationHandler(provider) { InnerHandler = inner };
        var http = new HttpClient(auth) { BaseAddress = new Uri("https://api.example.com/") };

        var response = await http.GetAsync("x");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        provider.InvalidateCount.Should().Be(1);
        provider.GetCount.Should().Be(2);
        inner.Requests.Should().HaveCount(2);
        inner.Requests[0].Headers.Authorization!.Parameter.Should().Be("first");
        inner.Requests[1].Headers.Authorization!.Parameter.Should().Be("second");
    }

    [Fact]
    public async Task Does_not_retry_for_non_401()
    {
        var provider = new CountingTokenProvider();
        var inner = new TestHttpMessageHandler { ResponseStatus = HttpStatusCode.InternalServerError };
        var auth = new AuthenticationHandler(provider) { InnerHandler = inner };
        var http = new HttpClient(auth) { BaseAddress = new Uri("https://api.example.com/") };

        var response = await http.GetAsync("x");

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        provider.InvalidateCount.Should().Be(0);
        inner.Requests.Should().HaveCount(1);
    }
}
