using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

public class ApiRequestTests
{
    private static RestClient MakeClient()
        => new(new HttpClient(new TestHttpMessageHandler()) { BaseAddress = new Uri("https://api.example.com/") });

    [Fact]
    public void BuildRequestUri_expands_path_tokens()
    {
        var client = MakeClient();
        var req = client.Request("api/orders/{id}").WithPath("id", 42);
        req.BuildRequestUri().Should().Be("api/orders/42");
    }

    [Fact]
    public void BuildRequestUri_appends_query_parameters()
    {
        var client = MakeClient();
        var uri = client.Request("api/orders/{id}")
            .WithPath("id", 42)
            .WithQuery("expand", "items")
            .WithQuery("page", 2)
            .BuildRequestUri();
        uri.Should().Be("api/orders/42?expand=items&page=2");
    }

    [Fact]
    public void BuildRequestUri_emits_repeated_keys_for_collections()
    {
        var client = MakeClient();
        var uri = client.Request("api/users")
            .WithQuery("Fields", new[] { "Id", "Name" })
            .BuildRequestUri();
        uri.Should().Be("api/users?Fields=Id&Fields=Name");
    }

    [Fact]
    public void WithPath_tuple_array_sets_multiple_tokens()
    {
        var client = MakeClient();
        var uri = client.Request("api/{a}/x/{b}")
            .WithPath(("a", 1), ("b", "two"))
            .BuildRequestUri();
        uri.Should().Be("api/1/x/two");
    }

    [Fact]
    public void WithQuery_object_reads_properties()
    {
        var client = MakeClient();
#pragma warning disable IL2026, IL3050
        var uri = client.Request("api/search")
            .WithQuery(new { q = "hello world", page = 2 })
            .BuildRequestUri();
#pragma warning restore IL2026, IL3050
        uri.Should().Be("api/search?q=hello%20world&page=2");
    }

    [Fact]
    public void Clone_produces_independent_copy()
    {
        var client = MakeClient();
        var original = client.Request("api/{id}").WithPath("id", 1).WithQuery("a", 1);
        var clone = original.Clone().WithQuery("a", 2);
        original.BuildRequestUri().Should().Be("api/1?a=1");
        clone.BuildRequestUri().Should().Be("api/1?a=1&a=2");
    }

    [Fact]
    public async Task WithHeader_formats_non_string_values_like_query_values()
    {
        var handler = new TestHttpMessageHandler();
        var client = new RestClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.example.com/") });

        await client.Request("x")
            .WithHeader("X-Count", 1234.5)
            .WithHeader("X-Flag", true)
            .WithHeader("X-Since", new DateOnly(2026, 12, 1))
            .WithHeader("X-Ids", new[] { 1, 2, 3 })
            .WithHeader("X-Skip", (object?)null)
            .GetAsync();

        var h = handler.LastRequest!.Headers;
        h.GetValues("X-Count").Should().Equal("1234.5");
        h.GetValues("X-Flag").Should().Equal("true");
        h.GetValues("X-Since").Should().Equal("2026-12-01");
        string.Join(",", h.GetValues("X-Ids")).Should().Be("1,2,3");
        h.Contains("X-Skip").Should().BeFalse();
    }
}
