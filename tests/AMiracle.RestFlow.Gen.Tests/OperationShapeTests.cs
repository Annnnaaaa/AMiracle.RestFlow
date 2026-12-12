using System.Text;
using System.Text.RegularExpressions;
using AMiracle.RestFlow.Gen.Core;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Gen.Tests;

/// <summary>
/// Covers the (verb × body × response) combinations the petstore fixture does not reach.
/// Two things can go wrong at an operation site and neither shows up as a build break in this
/// repo: the emitter can pick an overload that does not exist (consumer sees a compile error),
/// or one that exists but means something else — e.g. a body-less POST whose cancellation token
/// lands in the <c>object? body</c> parameter and gets serialized as the request body.
/// </summary>
public class OperationShapeTests
{
    private const string Ns = "Example.Shapes";
    private const string ClientName = "OrdersClient";

    private static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static GeneratorConfig Config(bool jsonContext) => new()
    {
        Spec = FixturePath("operation-shapes.json"),
        Namespace = Ns,
        ClientName = ClientName,
        JsonContext = jsonContext,
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Every_operation_shape_compiles(bool jsonContext)
    {
        var result = await new Generator().GenerateAsync(Config(jsonContext));

        // Bare Roslyn does not run the System.Text.Json source generator, so in AOT mode we
        // stand in for it — deriving the stub from the emitted [JsonSerializable] registrations,
        // which is exactly the contract the call sites depend on.
        var extra = jsonContext
            ? new[] { ("JsonContextStub.cs", JsonContextStub(result)) }
            : Array.Empty<(string, string)>();

        var diagnostics = TestCompiler.Compile(result.Files, extra);
        if (diagnostics.Count > 0)
            Assert.Fail("Generated code failed to compile:\n" + TestCompiler.Dump(diagnostics));
    }

    [Fact]
    public async Task Body_less_writes_never_pass_the_cancellation_token_as_a_body()
    {
        var result = await new Generator().GenerateAsync(Config(jsonContext: false));
        var orders = Source(result, "Orders.cs");

        // POST /orders/{id}/cancel — no request body, no response body.
        orders.Should().Contain("await _req.PostAsync(cancellationToken).ConfigureAwait(false);");
        // POST /orders/{id}/reopen — no request body, response body.
        orders.Should().Contain("await _req.PostAsync<Order?>(cancellationToken).ConfigureAwait(false)");
        // PUT and PATCH take the same path.
        orders.Should().Contain("await _req.PutAsync(cancellationToken).ConfigureAwait(false);");
        orders.Should().Contain("await _req.PatchAsync<Order?>(cancellationToken).ConfigureAwait(false)");
    }

    [Fact]
    public async Task Verbs_without_a_dedicated_body_overload_route_through_SendAsync()
    {
        var result = await new Generator().GenerateAsync(Config(jsonContext: false));
        var orders = Source(result, "Orders.cs");

        // DELETE with a body has a dedicated overload.
        orders.Should().Contain("await _req.DeleteAsync(body, cancellationToken).ConfigureAwait(false);");
        orders.Should().Contain("await _req.DeleteAsync<Order?>(body, cancellationToken).ConfigureAwait(false)");
        // GET with a body does not, so it falls back to the generic send.
        orders.Should().Contain("_req.SendAsync<IReadOnlyList<Order>?>(HttpMethod.Get, body, cancellationToken)");
        // GET with no response body.
        orders.Should().Contain("await _req.GetAsync(cancellationToken).ConfigureAwait(false);");
    }

    [Fact]
    public async Task Head_and_options_return_the_raw_response()
    {
        var result = await new Generator().GenerateAsync(Config(jsonContext: false));
        var iface = Source(result, "IOrders.cs");
        var orders = Source(result, "Orders.cs");

        iface.Should().Contain("Task<HttpResponseMessage> OrderExistsAsync(");
        iface.Should().Contain("Task<HttpResponseMessage> OrderOptionsAsync(");
        orders.Should().Contain("return await _req.HeadAsync(cancellationToken).ConfigureAwait(false);");
        orders.Should().Contain("return await _req.OptionsAsync(cancellationToken).ConfigureAwait(false);");
    }

    [Fact]
    public async Task Aot_mode_routes_every_serializing_call_through_the_json_context()
    {
        var result = await new Generator().GenerateAsync(Config(jsonContext: true));
        var orders = Source(result, "Orders.cs");
        var declared = DeclaredTypeInfoProperties(result);

        var accessors = Regex.Matches(orders, @$"{ClientName}JsonContext\.Default\.(\w+)")
            .Select(m => m.Groups[1].Value)
            .ToList();

        accessors.Should().NotBeEmpty("generated clients must reference the context they ship with");
        accessors.Distinct().Should().BeSubsetOf(declared.Values,
            "every Ctx.Default.X call site must match a pinned TypeInfoPropertyName");

        // No reflection overload survives: those are the ones carrying [RequiresUnreferencedCode].
        orders.Should().NotContain("GetAsync<");
        orders.Should().NotContain("PostAsync<");
        orders.Should().NotContain("PutAsync<");
        orders.Should().NotContain("PatchAsync<");
        orders.Should().NotContain("DeleteAsync<");
        orders.Should().NotContain("SendAsync<");
    }

    [Fact]
    public async Task Json_context_pins_property_names_for_closed_generics()
    {
        var result = await new Generator().GenerateAsync(Config(jsonContext: true));
        var declared = DeclaredTypeInfoProperties(result);

        declared.Should().ContainKey("Order").WhoseValue.Should().Be("Order");
        declared.Should().ContainKey("IReadOnlyList<Order>").WhoseValue.Should().Be("IReadOnlyListOrder");
    }

    [Fact]
    public async Task Head_response_type_is_not_registered_for_serialization()
    {
        var result = await new Generator().GenerateAsync(Config(jsonContext: true));
        var context = Source(result, $"{ClientName}JsonContext.cs");

        // orderExists/orderOptions declare no content, and HEAD/OPTIONS never deserialize anyway.
        context.Should().NotContain("HttpResponseMessage");
    }

    internal static string Source(GeneratorResult result, string relativePath)
        => result.Files.Single(f => f.RelativePath == relativePath).Source;

    /// <summary>Map of registered C# type → pinned <c>TypeInfoPropertyName</c>, read back from the emitted context.</summary>
    private static Dictionary<string, string> DeclaredTypeInfoProperties(GeneratorResult result, string clientName = ClientName)
    {
        var context = Source(result, $"{clientName}JsonContext.cs");
        return Regex.Matches(context, @"\[JsonSerializable\(typeof\((?<type>[^)]+)\), TypeInfoPropertyName = ""(?<prop>\w+)""\)\]")
            .ToDictionary(m => m.Groups["type"].Value, m => m.Groups["prop"].Value, StringComparer.Ordinal);
    }

    /// <summary>
    /// Hand-rolled stand-in for what the System.Text.Json source generator would add to the
    /// emitted partial context, so the AOT call sites can be compiled here.
    /// </summary>
    internal static string JsonContextStub(GeneratorResult result, string ns = Ns, string clientName = ClientName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Text.Json;");
        sb.AppendLine("using System.Text.Json.Serialization.Metadata;");
        sb.AppendLine($"using {ns}.Models;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns};");
        sb.AppendLine();
        sb.AppendLine($"public partial class {clientName}JsonContext");
        sb.AppendLine("{");
        sb.AppendLine($"    public {clientName}JsonContext() : base(null) {{ }}");
        sb.AppendLine($"    public static {clientName}JsonContext Default {{ get; }} = new();");
        sb.AppendLine("    protected override JsonSerializerOptions? GeneratedSerializerOptions => null;");
        sb.AppendLine("    public override JsonTypeInfo? GetTypeInfo(Type type) => null;");
        foreach (var (type, property) in DeclaredTypeInfoProperties(result, clientName))
            sb.AppendLine($"    public JsonTypeInfo<{type}> {property} => null!;");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
