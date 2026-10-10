using AMiracle.RestFlow.Gen.Core;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Gen.Tests;

/// <summary>
/// Input-format behavior the golden suite does not reach: every golden fixture is JSON. A spec
/// written in YAML must generate exactly what its JSON equivalent does.
/// </summary>
public class SpecFormatTests
{
    private static Task<GeneratorResult> GenerateAsync(string fixture) => new Generator().GenerateAsync(new GeneratorConfig
    {
        Spec = Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture),
        Namespace = "Example.Formats",
        ClientName = "FormatsClient",
        JsonContext = true,
    });

    private static void ShouldEmitIdentically(GeneratorResult actual, GeneratorResult expected)
    {
        actual.Files.Select(f => f.RelativePath).Should().Equal(expected.Files.Select(f => f.RelativePath));
        foreach (var (a, e) in actual.Files.Zip(expected.Files))
            a.Source.Should().Be(e.Source, $"{a.RelativePath} must not depend on the spec's file format");
    }

    [Fact]
    public async Task Yaml_3_0_spec_generates_the_same_code_as_its_json_twin()
    {
        var json = await GenerateAsync("equivalence.json");
        var yaml = await GenerateAsync("equivalence.yaml");

        json.Files.Should().Contain(f => f.RelativePath == "Widgets.cs", "the fixture must actually produce a client");
        ShouldEmitIdentically(yaml, json);
    }

    [Fact]
    public async Task Yaml_3_1_spec_generates_the_same_code_as_its_json_twin()
    {
        var json = await GenerateAsync("minimal-3.1.json");
        var yaml = await GenerateAsync("minimal-3.1.yaml");

        ShouldEmitIdentically(yaml, json);
    }

    [Fact]
    public async Task OpenApi_3_2_spec_generates_the_same_code_as_its_3_1_twin()
    {
        var v31 = await GenerateAsync("minimal-3.1.json");
        var v32 = await GenerateAsync("minimal-3.2.json");

        ShouldEmitIdentically(v32, v31);
    }

    [Fact]
    public async Task A_3_1_multi_type_property_becomes_JsonElement_with_a_warning()
    {
        var result = await GenerateAsync("minimal-3.1.json");

        // type: ["string", "integer"] has no single C# type.
        var thing = result.Files.Single(f => f.RelativePath == Path.Combine("Models", "Thing.cs")).Source;
        thing.Should().Contain("System.Text.Json.JsonElement? Code");
        result.Model.Warnings.Should().Contain(w => w.Contains("JsonElement", StringComparison.Ordinal));
    }
}
