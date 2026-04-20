using System.Text.Json;
using AMiracle.RestFlow.FieldMask;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Tests;

public class FieldMaskJsonConverterTests
{
    private sealed record User(string Name, int Age);

    private sealed class UpdateRequest
    {
        public string? Name { get; set; }
        public FieldMask<User>? Mask { get; set; }
    }

    private static JsonSerializerOptions Opts()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        o.Converters.Add(new FieldMaskJsonConverterFactory());
        return o;
    }

#pragma warning disable IL2026, IL3050
    [Fact]
    public void Serializes_as_json_array_of_strings()
    {
        var mask = FieldMask<User>.For(u => u.Name, u => u.Age);

        var json = JsonSerializer.Serialize(mask, Opts());

        json.Should().Be("""["Name","Age"]""");
    }

    [Fact]
    public void Serializes_empty_mask_as_empty_array()
    {
        var mask = FieldMask<User>.Create();

        var json = JsonSerializer.Serialize(mask, Opts());

        json.Should().Be("[]");
    }

    [Fact]
    public void Deserializes_array_of_strings_back_into_mask()
    {
        var json = """["Name","Age"]""";

        var mask = JsonSerializer.Deserialize<FieldMask<User>>(json, Opts());

        mask.Should().NotBeNull();
        mask!.Paths.Should().Equal("Name", "Age");
    }

    [Fact]
    public void Deserializes_null_as_null()
    {
        var mask = JsonSerializer.Deserialize<FieldMask<User>>("null", Opts());
        mask.Should().BeNull();
    }

    [Fact]
    public void Throws_on_non_array_json()
    {
        var act = () => JsonSerializer.Deserialize<FieldMask<User>>("""{"a":1}""", Opts());
        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void Throws_on_non_string_entry()
    {
        var act = () => JsonSerializer.Deserialize<FieldMask<User>>("[1,2]", Opts());
        act.Should().Throw<JsonException>();
    }

    [Fact]
    public void Roundtrip_on_outer_body_property()
    {
        var req = new UpdateRequest
        {
            Name = "new",
            Mask = FieldMask<User>.For(u => u.Name),
        };

        var json = JsonSerializer.Serialize(req, Opts());
        json.Should().Contain(""""mask":["Name"]"""");

        var back = JsonSerializer.Deserialize<UpdateRequest>(json, Opts());
        back!.Name.Should().Be("new");
        back.Mask!.Paths.Should().Equal("Name");
    }
#pragma warning restore IL2026, IL3050
}
