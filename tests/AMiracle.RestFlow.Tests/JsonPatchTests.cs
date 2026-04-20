using System.Text.Json;
using AMiracle.RestFlow.Patches;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

public class JsonPatchTests
{
    [Fact]
    public void Operations_builder_appends_in_order()
    {
        var patch = JsonPatch.Operations()
            .Replace("/name", "newName")
            .Remove("/tempField")
            .Add("/tags/-", "hot");

        patch.Count.Should().Be(3);
        patch[0].Op.Should().Be("replace");
        patch[0].Path.Should().Be("/name");
        patch[0].Value.Should().Be("newName");

        patch[1].Op.Should().Be("remove");
        patch[1].Path.Should().Be("/tempField");
        patch[1].Value.Should().BeNull();

        patch[2].Op.Should().Be("add");
        patch[2].Path.Should().Be("/tags/-");
        patch[2].Value.Should().Be("hot");
    }

    [Fact]
    public void Move_and_Copy_set_from_and_path()
    {
        var patch = JsonPatch.Operations()
            .Move("/a", "/b")
            .Copy("/c", "/d");

        patch[0].Op.Should().Be("move");
        patch[0].From.Should().Be("/a");
        patch[0].Path.Should().Be("/b");

        patch[1].Op.Should().Be("copy");
        patch[1].From.Should().Be("/c");
        patch[1].Path.Should().Be("/d");
    }

    [Fact]
    public void Test_appends_test_operation()
    {
        var patch = JsonPatch.Operations().Test("/status", "active");

        patch.Single().Op.Should().Be("test");
        patch.Single().Path.Should().Be("/status");
        patch.Single().Value.Should().Be("active");
    }

    [Fact]
    public void Operation_appends_prebuilt_op()
    {
        var op = new JsonPatchOperation("replace", "/x", 1);
        var patch = JsonPatch.Operations().Operation(op);

        patch.Single().Should().BeSameAs(op);
    }

    [Fact]
    public void Operation_throws_on_null()
    {
        var act = () => JsonPatch.Operations().Operation(null!);
        act.Should().Throw<ArgumentNullException>();
    }

#pragma warning disable IL2026, IL3050
    [Fact]
    public void Serializes_add_with_value_and_omits_from()
    {
        var op = new JsonPatchOperation("add", "/tags/-", "hot");

        var json = JsonSerializer.Serialize(op);

        json.Should().Be("""{"op":"add","path":"/tags/-","value":"hot"}""");
    }

    [Fact]
    public void Serializes_remove_and_omits_value_and_from()
    {
        var op = new JsonPatchOperation("remove", "/tempField");

        var json = JsonSerializer.Serialize(op);

        json.Should().Be("""{"op":"remove","path":"/tempField"}""");
    }

    [Fact]
    public void Serializes_move_with_from_and_omits_value()
    {
        var op = new JsonPatchOperation("move", "/b", from: "/a");

        var json = JsonSerializer.Serialize(op);

        json.Should().Be("""{"op":"move","path":"/b","from":"/a"}""");
    }

    [Fact]
    public void Serializes_full_document_as_json_array()
    {
        var patch = JsonPatch.Operations()
            .Replace("/name", "newName")
            .Remove("/tempField")
            .Add("/tags/-", "hot");

        var json = JsonSerializer.Serialize((IReadOnlyList<JsonPatchOperation>)patch);

        json.Should().Be(
            """[{"op":"replace","path":"/name","value":"newName"},"""
            + """{"op":"remove","path":"/tempField"},"""
            + """{"op":"add","path":"/tags/-","value":"hot"}]""");
    }

    [Fact]
    public void Null_value_is_omitted_even_when_explicitly_passed()
    {
        // RFC 6902 allows a JSON null value for add/replace/test. Our default
        // converter omits it (WhenWritingNull). Documented trade-off: if a user
        // needs a literal null, they can pass JsonElement or a custom token.
        var op = new JsonPatchOperation("replace", "/x", value: null);

        var json = JsonSerializer.Serialize(op);

        json.Should().Be("""{"op":"replace","path":"/x"}""");
    }

    [Fact]
    public void Constructor_rejects_null_op_and_path()
    {
        ((Action)(() => new JsonPatchOperation(null!, "/x")))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => new JsonPatchOperation("add", null!)))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Enumerates_operations_in_order()
    {
        var patch = JsonPatch.Operations()
            .Add("/a", 1)
            .Add("/b", 2);

        var ops = patch.ToList();
        ops.Should().HaveCount(2);
        ops[0].Path.Should().Be("/a");
        ops[1].Path.Should().Be("/b");
    }
#pragma warning restore IL2026, IL3050
}
