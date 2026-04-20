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
}
