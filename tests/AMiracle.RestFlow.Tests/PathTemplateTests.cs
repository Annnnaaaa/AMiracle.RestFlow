using AMiracle.RestFlow.Internal;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

public class PathTemplateTests
{
    [Fact]
    public void Expand_substitutes_a_single_token()
    {
        var result = PathTemplate.Expand("api/orders/{id}", new Dictionary<string, object?> { ["id"] = 42 });
        result.Should().Be("api/orders/42");
    }

    [Fact]
    public void Expand_url_encodes_values()
    {
        var result = PathTemplate.Expand("api/items/{name}", new Dictionary<string, object?> { ["name"] = "a b/c?d" });
        result.Should().Be("api/items/a%20b%2Fc%3Fd");
    }

    [Fact]
    public void Expand_substitutes_multiple_tokens_in_order()
    {
        var result = PathTemplate.Expand("api/{a}/x/{b}", new Dictionary<string, object?> { ["a"] = 1, ["b"] = "two" });
        result.Should().Be("api/1/x/two");
    }

    [Fact]
    public void Expand_throws_when_token_missing()
    {
        Action act = () => PathTemplate.Expand("api/{missing}", new Dictionary<string, object?>());
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Expand_throws_on_unterminated_token()
    {
        Action act = () => PathTemplate.Expand("api/{id", new Dictionary<string, object?> { ["id"] = 1 });
        act.Should().Throw<FormatException>();
    }

    [Fact]
    public void Expand_is_noop_when_template_has_no_tokens()
    {
        var result = PathTemplate.Expand("api/plain/path", new Dictionary<string, object?>());
        result.Should().Be("api/plain/path");
    }

    [Fact]
    public void GetTokenNames_returns_all_tokens()
    {
        var tokens = PathTemplate.GetTokenNames("api/{a}/x/{b}/y/{c}");
        tokens.Should().Equal("a", "b", "c");
    }
}
