using AMiracle.RestFlow.Auth.Msal;
using FluentAssertions;
using Microsoft.Identity.Client;
using Xunit;

namespace AMiracle.RestFlow.Auth.Msal.Tests;

public class MsalTokenProviderTests
{
    [Fact]
    public void Options_require_at_least_one_scope()
    {
        Action act = () => new MsalTokenProvider(new MsalClientCredentialsOptions
        {
            TenantId = "tenant",
            ClientId = "client",
            ClientSecret = "secret",
        });

        act.Should().Throw<ArgumentException>().WithMessage("*scope*");
    }

    [Fact]
    public void Options_require_tenant_and_client_and_secret_when_no_factory()
    {
        var baseOpts = new Func<MsalClientCredentialsOptions>(() =>
        {
            var o = new MsalClientCredentialsOptions
            {
                TenantId = "tenant",
                ClientId = "client",
                ClientSecret = "secret",
            };
            o.Scopes.Add("https://api.example.com/.default");
            return o;
        });

        var missingTenant = baseOpts(); missingTenant.TenantId = "";
        var missingClient = baseOpts(); missingClient.ClientId = "";
        var missingSecret = baseOpts(); missingSecret.ClientSecret = "";

        new Action(() => new MsalTokenProvider(missingTenant)).Should().Throw<ArgumentException>();
        new Action(() => new MsalTokenProvider(missingClient)).Should().Throw<ArgumentException>();
        new Action(() => new MsalTokenProvider(missingSecret)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Factory_takes_precedence_and_skips_secret_validation()
    {
        var opts = new MsalClientCredentialsOptions
        {
            TenantId = "tenant",
            ClientId = "client",
            // No ClientSecret — factory provides the app.
            ConfidentialClientApplicationFactory = () =>
                ConfidentialClientApplicationBuilder
                    .Create(Guid.NewGuid().ToString())
                    .WithClientSecret("placeholder")
                    .WithAuthority(new Uri("https://login.microsoftonline.com/common"))
                    .Build(),
        };
        opts.Scopes.Add("https://api.example.com/.default");

        Action act = () => _ = new MsalTokenProvider(opts);
        act.Should().NotThrow();
    }

    [Fact]
    public void Scheme_defaults_to_Bearer_and_can_be_overridden()
    {
        var opts = new MsalClientCredentialsOptions
        {
            TenantId = "tenant",
            ClientId = "client",
            ClientSecret = "secret",
            Scheme = "Bearer",
        };
        opts.Scopes.Add("scope/.default");

        new MsalTokenProvider(opts).Scheme.Should().Be("Bearer");

        opts.Scheme = "PoP";
        new MsalTokenProvider(opts).Scheme.Should().Be("PoP");
    }

    [Fact]
    public async Task Invalidate_does_not_throw_for_client_credentials()
    {
        var opts = new MsalClientCredentialsOptions
        {
            TenantId = "tenant",
            ClientId = "client",
            ClientSecret = "secret",
        };
        opts.Scopes.Add("scope/.default");

        var provider = new MsalTokenProvider(opts);
        await provider.InvalidateAsync();          // must not throw
    }

    [Fact]
    public async Task Repeated_calls_are_served_from_the_MSAL_cache()
    {
        var tokens = new TokenEndpoint();
        var provider = new MsalTokenProvider(BuildApp(tokens), ["scope/.default"]);

        (await provider.GetTokenAsync()).Should().Be("token-1");
        (await provider.GetTokenAsync()).Should().Be("token-1");

        tokens.Requests.Should().Be(1, "MSAL caches the token for its lifetime");
    }

    [Fact]
    public async Task Invalidate_forces_the_next_acquisition_past_the_cache()
    {
        var tokens = new TokenEndpoint();
        var provider = new MsalTokenProvider(BuildApp(tokens), ["scope/.default"]);

        (await provider.GetTokenAsync()).Should().Be("token-1");

        // This is what AuthenticationHandler does on a 401. Without a force-refresh the retry
        // would re-send the token the server just rejected.
        await provider.InvalidateAsync();

        (await provider.GetTokenAsync()).Should().Be("token-2");
        tokens.Requests.Should().Be(2);

        // The force-refresh is one-shot: the cache is in play again afterwards.
        (await provider.GetTokenAsync()).Should().Be("token-2");
        tokens.Requests.Should().Be(2);
    }

    private static IConfidentialClientApplication BuildApp(TokenEndpoint tokens)
        => ConfidentialClientApplicationBuilder
            .Create("11111111-1111-1111-1111-111111111111")
            .WithClientSecret("secret")
            .WithAuthority("https://login.microsoftonline.com/22222222-2222-2222-2222-222222222222/")
            .WithInstanceDiscovery(false)
            .WithHttpClientFactory(new StubHttpClientFactory(tokens))
            .Build();

    /// <summary>Canned STS that hands out a fresh token on every call and counts them.</summary>
    private sealed class TokenEndpoint : HttpMessageHandler
    {
        private int _issued;

        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var token = $"token-{++_issued}";
            var json = $$"""
                {"token_type":"Bearer","expires_in":3600,"ext_expires_in":3600,"access_token":"{{token}}"}
                """;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class StubHttpClientFactory : IMsalHttpClientFactory
    {
        private readonly HttpClient _client;
        public StubHttpClientFactory(HttpMessageHandler handler) => _client = new HttpClient(handler);
        public HttpClient GetHttpClient() => _client;
    }
}
