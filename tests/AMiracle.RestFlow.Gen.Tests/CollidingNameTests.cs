using AMiracle.RestFlow.Gen.Core;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Gen.Tests;

/// <summary>
/// Every emitted file opens with <c>using System;</c> and friends, so a schema named <c>String</c>
/// or <c>Task</c> makes each of its reference sites ambiguous (CS0104) — the generated code simply
/// does not compile. Such names get a suffix, consistently at declaration and reference sites.
/// </summary>
public class CollidingNameTests
{
    private static async Task<GeneratorResult> GenerateAsync(bool jsonContext = false)
        => await new Generator().GenerateAsync(new GeneratorConfig
        {
            Spec = Path.Combine(AppContext.BaseDirectory, "Fixtures", "colliding-names.json"),
            Namespace = "Example.Collisions",
            ClientName = "CollisionsClient",
            JsonContext = jsonContext,
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Colliding_schema_names_still_compile(bool jsonContext)
    {
        var result = await GenerateAsync(jsonContext);

        var extra = jsonContext
            ? new[] { ("JsonContextStub.cs", JsonContextStub(result)) }
            : Array.Empty<(string, string)>();

        var diagnostics = TestCompiler.Compile(result.Files, extra);
        if (diagnostics.Count > 0)
            Assert.Fail("Generated code failed to compile:\n" + TestCompiler.Dump(diagnostics));
    }

    [Fact]
    public async Task Imported_type_names_are_suffixed_at_every_site()
    {
        var result = await GenerateAsync();
        var paths = result.Files.Select(f => f.RelativePath.Replace('\\', '/')).ToList();

        paths.Should().Contain("Models/StringModel.cs");
        paths.Should().Contain("Models/TaskModel.cs");

        // Reference sites agree with the declaration.
        var things = result.Files.Single(f => f.RelativePath == "Things.cs").Source;
        things.Should().Contain("Task<StringModel?> GetThingAsync(");
        things.Should().Contain("Task<TaskModel?> CreateThingAsync(HttpServer body");

        // A property referencing the renamed type uses the same name.
        var task = result.Files.Single(f => f.RelativePath.EndsWith("TaskModel.cs", StringComparison.Ordinal)).Source;
        task.Should().Contain("HttpServer? Server");
    }

    [Fact]
    public async Task Acronym_runs_split_into_words()
    {
        var result = await GenerateAsync();

        result.Files.Select(f => f.RelativePath.Replace('\\', '/'))
            .Should().Contain("Models/HttpServer.cs", "HTTPServer is Http + Server, not Httpserver");

        var server = result.Files.Single(f => f.RelativePath.EndsWith("HttpServer.cs", StringComparison.Ordinal)).Source;
        server.Should().Contain("HttpPort");
    }

    [Fact]
    public async Task A_rename_is_reported_as_a_warning()
    {
        var result = await GenerateAsync();

        result.Model.Warnings.Should().Contain(w => w.Contains("'String'", StringComparison.Ordinal)
                                                 && w.Contains("StringModel", StringComparison.Ordinal));
    }

    private static string JsonContextStub(GeneratorResult result)
    {
        var context = result.Files.Single(f => f.RelativePath == "CollisionsClientJsonContext.cs").Source;
        var registrations = System.Text.RegularExpressions.Regex
            .Matches(context, @"\[JsonSerializable\(typeof\((?<type>[^)]+)\), TypeInfoPropertyName = ""(?<prop>\w+)""\)\]");

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Text.Json;");
        sb.AppendLine("using System.Text.Json.Serialization.Metadata;");
        sb.AppendLine("using Example.Collisions.Models;");
        sb.AppendLine();
        sb.AppendLine("namespace Example.Collisions;");
        sb.AppendLine();
        sb.AppendLine("public partial class CollisionsClientJsonContext");
        sb.AppendLine("{");
        sb.AppendLine("    public CollisionsClientJsonContext() : base(null) { }");
        sb.AppendLine("    public static CollisionsClientJsonContext Default { get; } = new();");
        sb.AppendLine("    protected override JsonSerializerOptions? GeneratedSerializerOptions => null;");
        sb.AppendLine("    public override JsonTypeInfo? GetTypeInfo(Type type) => null;");
        foreach (System.Text.RegularExpressions.Match m in registrations)
            sb.AppendLine($"    public JsonTypeInfo<{m.Groups["type"].Value}> {m.Groups["prop"].Value} => null!;");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
