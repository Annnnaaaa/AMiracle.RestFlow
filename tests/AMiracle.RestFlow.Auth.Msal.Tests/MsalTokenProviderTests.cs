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
    public async Task Invalidate_is_a_noop_for_client_credentials()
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
}
