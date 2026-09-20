using System.Net;
using AMiracle.RestFlow.Auth;
using AMiracle.RestFlow.DependencyInjection;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AMiracle.RestFlow.Tests;

public class ServiceCollectionTests
{
    [Fact]
    public void AddRestFlow_registers_resolvable_client()
    {
        var services = new ServiceCollection();
        services.AddRestFlow("demo", o => o.BaseAddress = "https://api.example.com/");
        using var sp = services.BuildServiceProvider();

        var client = sp.GetRequiredService<RestClient>();
        client.Should().NotBeNull();
        client.Options.BaseAddress.Should().Be("https://api.example.com/");
    }

    [Fact]
    public void AddRestFlow_honors_default_headers_from_configure()
    {
        var services = new ServiceCollection();
        services.AddRestFlow("demo", o =>
        {
            o.BaseAddress = "https://api.example.com/";
            o.DefaultHeaders["X-Foo"] = "bar";
        });
        using var sp = services.BuildServiceProvider();

        var client = sp.GetRequiredService<RestClient>();
        client.Options.DefaultHeaders["X-Foo"].Should().Be("bar");
    }

    [Fact]
    public void Unkeyed_RestClient_resolves_the_first_registration()
    {
        var services = new ServiceCollection();
        services.AddRestFlow("first", o => o.BaseAddress = "https://first.example.com/");
        services.AddRestFlow("second", o => o.BaseAddress = "https://second.example.com/");
        using var sp = services.BuildServiceProvider();

        sp.GetRequiredService<RestClient>().Options.BaseAddress.Should().Be("https://first.example.com/");

        // Both remain reachable by key.
        sp.GetRequiredKeyedService<RestClient>("second").Options.BaseAddress.Should().Be("https://second.example.com/");
    }

    [Fact]
    public void Token_provider_is_a_singleton_and_disposed_with_the_container()
    {
        var services = new ServiceCollection();
        services.AddRestFlow("demo", o => o.BaseAddress = "https://api.example.com/")
                .AddTokenProvider<DisposableTokenProvider>();

        var sp = services.BuildServiceProvider();
        var a = sp.GetRequiredService<DisposableTokenProvider>();
        var b = sp.GetRequiredService<DisposableTokenProvider>();

        // A per-handler provider would throw its token cache away every time IHttpClientFactory
        // recycles the chain.
        a.Should().BeSameAs(b);

        sp.Dispose();
        a.Disposed.Should().BeTrue();
    }

    [Fact]
    public async Task Each_client_gets_its_own_token_provider()
    {
        var first = new TestHttpMessageHandler { ResponseStatus = HttpStatusCode.NoContent };
        var second = new TestHttpMessageHandler { ResponseStatus = HttpStatusCode.NoContent };

        var services = new ServiceCollection();
        services.AddRestFlow("first", o => o.BaseAddress = "https://first.example.com/")
                .AddTokenProvider<FirstTokenProvider>()
                .ConfigurePrimaryHttpMessageHandler(() => first);
        services.AddRestFlow("second", o => o.BaseAddress = "https://second.example.com/")
                .AddTokenProvider<SecondTokenProvider>()
                .ConfigurePrimaryHttpMessageHandler(() => second);

        using var sp = services.BuildServiceProvider();

        await sp.GetRequiredKeyedService<RestClient>("first").DeleteAsync("x");
        await sp.GetRequiredKeyedService<RestClient>("second").DeleteAsync("x");

        first.LastRequest!.Headers.Authorization!.Parameter.Should().Be("first-token");
        second.LastRequest!.Headers.Authorization!.Parameter.Should().Be("second-token");
    }

    private sealed class DisposableTokenProvider : ITokenProvider, IDisposable
    {
        public bool Disposed { get; private set; }
        public string Scheme => "Bearer";
        public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken = default) => new("t");
        public ValueTask InvalidateAsync(CancellationToken cancellationToken = default) => default;
        public void Dispose() => Disposed = true;
    }

    private sealed class FirstTokenProvider : ITokenProvider
    {
        public string Scheme => "Bearer";
        public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken = default) => new("first-token");
        public ValueTask InvalidateAsync(CancellationToken cancellationToken = default) => default;
    }

    private sealed class SecondTokenProvider : ITokenProvider
    {
        public string Scheme => "Bearer";
        public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken = default) => new("second-token");
        public ValueTask InvalidateAsync(CancellationToken cancellationToken = default) => default;
    }
}
