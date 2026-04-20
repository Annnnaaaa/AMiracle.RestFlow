using System.Text;
using AMiracle.RestFlow.Query;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

public class DefaultQueryFormatterTests
{
    [Fact]
    public void Emits_single_scalar()
    {
        var sb = new StringBuilder("api/x");
        DefaultQueryFormatter.Instance.AppendQuery(sb,
            [new KeyValuePair<string, object?>("id", 42)],
            hasExistingQuery: false);
        sb.ToString().Should().Be("api/x?id=42");
    }

    [Fact]
    public void Emits_multiple_scalars_with_ampersands()
    {
        var sb = new StringBuilder("api/x");
        DefaultQueryFormatter.Instance.AppendQuery(sb,
            [
                new KeyValuePair<string, object?>("a", 1),
                new KeyValuePair<string, object?>("b", "two"),
            ],
            hasExistingQuery: false);
        sb.ToString().Should().Be("api/x?a=1&b=two");
    }

    [Fact]
    public void Repeats_keys_for_collections_form_explode()
    {
        var sb = new StringBuilder("api/x");
        DefaultQueryFormatter.Instance.AppendQuery(sb,
            [new KeyValuePair<string, object?>("Fields", new[] { "Id", "Name" })],
            hasExistingQuery: false);
        sb.ToString().Should().Be("api/x?Fields=Id&Fields=Name");
    }

    [Fact]
    public void Skips_null_values()
    {
        var sb = new StringBuilder("api/x");
        DefaultQueryFormatter.Instance.AppendQuery(sb,
            [
                new KeyValuePair<string, object?>("a", null),
                new KeyValuePair<string, object?>("b", 7),
            ],
            hasExistingQuery: false);
        sb.ToString().Should().Be("api/x?b=7");
    }

    [Fact]
    public void Url_encodes_keys_and_values()
    {
        var sb = new StringBuilder("api/x");
        DefaultQueryFormatter.Instance.AppendQuery(sb,
            [new KeyValuePair<string, object?>("a b", "c d/e")],
            hasExistingQuery: false);
        sb.ToString().Should().Be("api/x?a%20b=c%20d%2Fe");
    }

    [Fact]
    public void Uses_ampersand_when_existing_query()
    {
        var sb = new StringBuilder("api/x?seed=1");
        DefaultQueryFormatter.Instance.AppendQuery(sb,
            [new KeyValuePair<string, object?>("a", 2)],
            hasExistingQuery: true);
        sb.ToString().Should().Be("api/x?seed=1&a=2");
    }

    [Fact]
    public void Boolean_values_serialize_lowercase()
    {
        var sb = new StringBuilder("api/x");
        DefaultQueryFormatter.Instance.AppendQuery(sb,
            [new KeyValuePair<string, object?>("flag", true)],
            hasExistingQuery: false);
        sb.ToString().Should().Be("api/x?flag=true");
    }
}
