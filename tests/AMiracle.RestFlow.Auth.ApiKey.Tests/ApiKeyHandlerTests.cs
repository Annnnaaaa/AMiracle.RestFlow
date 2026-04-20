using AMiracle.RestFlow.Auth.ApiKey;
using AMiracle.RestFlow.Testing;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Auth.ApiKey.Tests;

public class ApiKeyHandlerTests
{
    [Fact]
    public async Task Header_placement_writes_raw_key()
    {
        var (client, fake) = BuildClient(new ApiKeyOptions { Name = "X-Api-Key" }, "secret-123");

        await client.GetAsync("https://api.example.com/ping");

        fake.Recorder.Requests.Should().ContainSingle()
            .Which.GetHeader("X-Api-Key").Should().Be("secret-123");
    }

    [Fact]
    public async Task Header_placement_applies_scheme_prefix_when_set()
    {
        var (client, fake) = BuildClient(new ApiKeyOptions { Name = "Authorization", Scheme = "ApiKey" }, "secret-123");

        await client.GetAsync("https://api.example.com/ping");

        fake.Recorder.Requests[0].GetHeader("Authorization").Should().Be("ApiKey secret-123");
    }

    [Fact]
    public async Task Query_placement_appends_key_to_query_string()
    {
        var (client, fake) = BuildClient(new ApiKeyOptions { Name = "api_key", Placement = ApiKeyPlacement.Query }, "abc");

        await client.GetAsync("https://api.example.com/ping");

        fake.Recorder.Requests[0].Uri!.Query.Should().Be("?api_key=abc");
    }

    [Fact]
    public async Task Query_placement_preserves_existing_query_string()
    {
        var (client, fake) = BuildClient(new ApiKeyOptions { Name = "api_key", Placement = ApiKeyPlacement.Query }, "abc");

        await client.GetAsync("https://api.example.com/ping?x=1");

        fake.Recorder.Requests[0].Uri!.Query.Should().Be("?x=1&api_key=abc");
    }

    [Fact]
    public async Task Query_placement_url_encodes_name_and_value()
    {
        var (client, fake) = BuildClient(new ApiKeyOptions { Name = "api key", Placement = ApiKeyPlacement.Query }, "a b+c");

        await client.GetAsync("https://api.example.com/ping");

        fake.Recorder.Requests[0].Uri!.Query.Should().Be("?api%20key=a%20b%2Bc");
    }

    [Fact]
    public async Task Empty_key_skips_both_header_and_query_mutation()
    {
        var (client, fake) = BuildClient(new ApiKeyOptions { Name = "X-Api-Key" }, "");

        await client.GetAsync("https://api.example.com/ping");

        fake.Recorder.Requests[0].Headers.ContainsKey("X-Api-Key").Should().BeFalse();
    }

    [Fact]
    public async Task Caching_provider_reuses_value_within_ttl()
    {
        var calls = 0;
        var inner = new RotatingApiKeyProvider(_ => { calls++; return new ValueTask<string>("v" + calls); });
        var caching = new CachingApiKeyProvider(inner, TimeSpan.FromMinutes(5));

        var v1 = await caching.GetKeyAsync();
        var v2 = await caching.GetKeyAsync();

        v1.Should().Be("v1");
        v2.Should().Be("v1");
        calls.Should().Be(1);
    }

    [Fact]
    public async Task Caching_provider_refetches_after_ttl()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var calls = 0;
        var inner = new RotatingApiKeyProvider(_ => { calls++; return new ValueTask<string>("v" + calls); });
        var caching = new CachingApiKeyProvider(inner, TimeSpan.FromMinutes(1), time);

        var v1 = await caching.GetKeyAsync();
        time.Advance(TimeSpan.FromMinutes(2));
        var v2 = await caching.GetKeyAsync();

        v1.Should().Be("v1");
        v2.Should().Be("v2");
        calls.Should().Be(2);
    }

    [Fact]
    public void Handler_validates_options_name()
    {
        Action act = () => new ApiKeyHandler(new StaticApiKeyProvider("x"), new ApiKeyOptions { Name = "" });
        act.Should().Throw<ArgumentException>();
    }

    private static (HttpClient client, FakeHttpMessageHandler fake) BuildClient(ApiKeyOptions opts, string key)
    {
        var fake = new FakeHttpMessageHandler { DefaultStatus = System.Net.HttpStatusCode.OK };
        var handler = new ApiKeyHandler(new StaticApiKeyProvider(key), opts) { InnerHandler = fake };
        return (new HttpClient(handler), fake);
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;
        public FakeTimeProvider(DateTimeOffset now) { _now = now; }
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) { _now = _now.Add(delta); }
    }
}
