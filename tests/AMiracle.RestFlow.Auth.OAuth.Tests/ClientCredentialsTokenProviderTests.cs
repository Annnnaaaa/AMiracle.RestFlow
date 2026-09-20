using System.Net;
using AMiracle.RestFlow.Auth.OAuth;
using AMiracle.RestFlow.Testing;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Auth.OAuth.Tests;

public class ClientCredentialsTokenProviderTests
{
    private static OAuthClientCredentialsOptions BaseOptions() => new()
    {
        TokenEndpoint = "https://login.example.com/oauth2/token",
        ClientId = "client-id",
        ClientSecret = "client-secret",
    };

    [Fact]
    public async Task Fetches_token_and_posts_form_urlencoded_grant_body()
    {
        var fake = new FakeHttpMessageHandler();
        fake.When(r => r.Method == HttpMethod.Post && r.RequestUri!.AbsoluteUri == "https://login.example.com/oauth2/token")
            .RespondJson("""{"access_token":"tok-1","token_type":"Bearer","expires_in":3600}""");

        var provider = new ClientCredentialsTokenProvider(new HttpClient(fake), BaseOptions());

        var token = await provider.GetTokenAsync();

        token.Should().Be("tok-1");
        var captured = fake.Recorder.Requests.Single();
        captured.GetHeader("Content-Type").Should().Be("application/x-www-form-urlencoded");
        captured.BodyText.Should().Contain("grant_type=client_credentials");
        captured.BodyText.Should().Contain("client_id=client-id");
        captured.BodyText.Should().Contain("client_secret=client-secret");
    }

    [Fact]
    public async Task Includes_scope_and_additional_parameters_when_configured()
    {
        var fake = new FakeHttpMessageHandler();
        fake.When(_ => true).RespondJson("""{"access_token":"t","expires_in":60}""");

        var opts = BaseOptions();
        opts.Scope = "read write";
        opts.AdditionalParameters["audience"] = "https://api.example.com";

        var provider = new ClientCredentialsTokenProvider(new HttpClient(fake), opts);
        await provider.GetTokenAsync();

        var body = fake.Recorder.Requests.Single().BodyText!;
        body.Should().Contain("scope=read+write");
        body.Should().Contain("audience=https%3A%2F%2Fapi.example.com");
    }

    [Fact]
    public async Task Caches_token_across_calls()
    {
        var fake = new FakeHttpMessageHandler();
        fake.When(_ => true).RespondJson("""{"access_token":"t","expires_in":3600}""");

        var provider = new ClientCredentialsTokenProvider(new HttpClient(fake), BaseOptions());

        await provider.GetTokenAsync();
        await provider.GetTokenAsync();
        await provider.GetTokenAsync();

        fake.Recorder.Count.Should().Be(1);
    }

    [Fact]
    public async Task Invalidate_forces_refetch()
    {
        var fake = new FakeHttpMessageHandler();
        var count = 0;
        fake.When(_ => true).RespondWith((_, _) =>
        {
            count++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"access_token\":\"t" + count + "\",\"expires_in\":3600}", System.Text.Encoding.UTF8, "application/json"),
            });
        });

        var provider = new ClientCredentialsTokenProvider(new HttpClient(fake), BaseOptions());
        var first = await provider.GetTokenAsync();
        await provider.InvalidateAsync();
        var second = await provider.GetTokenAsync();

        first.Should().Be("t1");
        second.Should().Be("t2");
    }

    [Fact]
    public async Task Refetches_after_expiry_with_skew()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var fake = new FakeHttpMessageHandler();
        var count = 0;
        fake.When(_ => true).RespondWith((_, _) =>
        {
            count++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"access_token\":\"t" + count + "\",\"expires_in\":120}", System.Text.Encoding.UTF8, "application/json"),
            });
        });

        var opts = BaseOptions();
        opts.RefreshSkew = TimeSpan.FromSeconds(30);

        var provider = new ClientCredentialsTokenProvider(new HttpClient(fake), opts, time);

        var t1 = await provider.GetTokenAsync();
        time.Advance(TimeSpan.FromSeconds(80));           // well within lifetime even after skew
        var t2 = await provider.GetTokenAsync();
        time.Advance(TimeSpan.FromSeconds(20));           // now past (120s - 30s skew = 90s)
        var t3 = await provider.GetTokenAsync();

        t1.Should().Be("t1");
        t2.Should().Be("t1");
        t3.Should().Be("t2");
    }

    [Fact]
    public async Task Token_shorter_than_the_skew_is_still_cached()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var fake = new FakeHttpMessageHandler();
        var count = 0;
        fake.When(_ => true).RespondWith((_, _) =>
        {
            count++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"access_token\":\"t" + count + "\",\"expires_in\":30}", System.Text.Encoding.UTF8, "application/json"),
            });
        });

        // expires_in (30s) is below the default 60s skew: subtracting it would put the expiry in
        // the past and send every single request to the token endpoint.
        var provider = new ClientCredentialsTokenProvider(new HttpClient(fake), BaseOptions(), time);

        (await provider.GetTokenAsync()).Should().Be("t1");
        time.Advance(TimeSpan.FromSeconds(10));
        (await provider.GetTokenAsync()).Should().Be("t1");

        fake.Recorder.Count.Should().Be(1, "a short-lived token still gets half its lifetime of cache");

        // ...and it does expire: half of 30s is 15s.
        time.Advance(TimeSpan.FromSeconds(10));
        (await provider.GetTokenAsync()).Should().Be("t2");
    }

    [Fact]
    public async Task Non_success_raises_OAuthException_with_error_fields()
    {
        var fake = new FakeHttpMessageHandler();
        fake.When(_ => true)
            .Respond(HttpStatusCode.BadRequest, """{"error":"invalid_client","error_description":"client auth failed"}""", "application/json");

        var provider = new ClientCredentialsTokenProvider(new HttpClient(fake), BaseOptions());

        Func<Task> act = async () => await provider.GetTokenAsync();
        var ex = await act.Should().ThrowAsync<OAuthException>();
        ex.Which.Error.Should().Be("invalid_client");
        ex.Which.ErrorDescription.Should().Be("client auth failed");
        ex.Which.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task Response_without_access_token_raises()
    {
        var fake = new FakeHttpMessageHandler();
        fake.When(_ => true).RespondJson("""{"expires_in":3600}""");

        var provider = new ClientCredentialsTokenProvider(new HttpClient(fake), BaseOptions());

        Func<Task> act = async () => await provider.GetTokenAsync();
        await act.Should().ThrowAsync<OAuthException>();
    }

    [Fact]
    public void Missing_required_options_fail_fast()
    {
        Action a1 = () => new ClientCredentialsTokenProvider(new HttpClient(), new OAuthClientCredentialsOptions { TokenEndpoint = "", ClientId = "x", ClientSecret = "y" });
        Action a2 = () => new ClientCredentialsTokenProvider(new HttpClient(), new OAuthClientCredentialsOptions { TokenEndpoint = "https://x/", ClientId = "", ClientSecret = "y" });
        Action a3 = () => new ClientCredentialsTokenProvider(new HttpClient(), new OAuthClientCredentialsOptions { TokenEndpoint = "https://x/", ClientId = "x", ClientSecret = "" });

        a1.Should().Throw<ArgumentException>();
        a2.Should().Throw<ArgumentException>();
        a3.Should().Throw<ArgumentException>();
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;
        public FakeTimeProvider(DateTimeOffset now) { _now = now; }
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) { _now = _now.Add(delta); }
    }
}
