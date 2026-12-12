using AMiracle.RestFlow.Gen.Core;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Gen.Tests;

/// <summary>
/// Header parameters, enum wire values and parameter-name collisions. Before these were emitted,
/// header parameters were dropped from generated methods, and enums were sent by their C# names
/// (<c>InStock</c>) instead of the API's values (<c>in-stock</c>) in JSON, paths, queries and headers.
/// </summary>
public class ParameterTests
{
    private static GeneratorConfig Config(bool jsonContext) => new()
    {
        Spec = Path.Combine(AppContext.BaseDirectory, "Fixtures", "parameters.json"),
        Namespace = "Example.Params",
        ClientName = "ParamsClient",
        JsonContext = jsonContext,
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Generated_code_compiles(bool jsonContext)
    {
        var result = await new Generator().GenerateAsync(Config(jsonContext));
        var extra = jsonContext
            ? new[] { ("JsonContextStub.cs", OperationShapeTests.JsonContextStub(result, "Example.Params", "ParamsClient")) }
            : Array.Empty<(string, string)>();

        var diagnostics = TestCompiler.Compile(result.Files, extra);
        if (diagnostics.Count > 0)
            Assert.Fail("Generated code failed to compile:\n" + TestCompiler.Dump(diagnostics));
    }

    [Fact]
    public async Task Header_parameters_become_method_parameters()
    {
        var items = OperationShapeTests.Source(await new Generator().GenerateAsync(Config(true)), "Items.cs");

        items.Should().Contain("string xRequestId,", "a required header has no default");
        items.Should().Contain("string? ifNoneMatch = null");
        items.Should().Contain("int? xPageSize = null");
        items.Should().Contain("_req.WithHeader(\"X-Request-ID\", xRequestId);");
        items.Should().Contain("if (ifNoneMatch is not null) _req.WithHeader(\"If-None-Match\", ifNoneMatch);");
        items.Should().Contain("if (xPageSize is not null) _req.WithHeader(\"X-Page-Size\", xPageSize);");
        items.Should().Contain("if (xTags is not null) _req.WithHeader(\"X-Tags\", xTags);");
    }

    [Fact]
    public async Task Accept_and_Authorization_header_parameters_are_ignored()
    {
        // OpenAPI: such parameter definitions "SHALL be ignored" — the client owns them.
        var items = OperationShapeTests.Source(await new Generator().GenerateAsync(Config(true)), "Items.cs");

        items.Should().NotContain("\"Accept\"").And.NotContain("\"Authorization\"");
        items.Should().NotContain(" accept").And.NotContain(" authorization");
    }

    [Fact]
    public async Task Colliding_parameter_names_get_a_location_suffix()
    {
        var items = OperationShapeTests.Source(await new Generator().GenerateAsync(Config(true)), "Items.cs");

        items.Should().Contain("StockStatus? status = null", "the query parameter keeps the plain name");
        items.Should().Contain("StockStatus? statusHeader = null");
        items.Should().Contain("string? bodyQuery = null", "\"body\" is the request-body parameter's name");
        items.Should().Contain("_req.WithQuery(\"body\", bodyQuery)");
    }

    [Fact]
    public async Task Enums_carry_their_wire_values()
    {
        var result = await new Generator().GenerateAsync(Config(true));
        var model = OperationShapeTests.Source(result, Path.Combine("Models", "StockStatus.cs"));
        var items = OperationShapeTests.Source(result, "Items.cs");

        // JSON: the attribute System.Text.Json reads (it ignores [EnumMember]) and the AOT-safe converter.
        model.Should().Contain("[JsonConverter(typeof(JsonStringEnumConverter<StockStatus>))]");
        model.Should().Contain("[JsonStringEnumMemberName(\"in-stock\")]");
        model.Should().NotContain("EnumMember(");
        model.Should().Contain("StockStatus.OutOfStock => \"out_of_stock\",");

        // Paths, queries and headers are not JSON: they go through ToWireValue().
        items.Should().Contain("_req.WithPath(\"status\", status.ToWireValue());");
        items.Should().Contain("if (status is not null) _req.WithQuery(\"status\", status.Value.ToWireValue());");
        items.Should().Contain("if (statuses is not null) _req.WithQuery(\"statuses\", global::System.Linq.Enumerable.Select(statuses, v => v.ToWireValue()));");
        items.Should().Contain("if (statusHeader is not null) _req.WithHeader(\"status\", statusHeader.Value.ToWireValue());");
    }
}
