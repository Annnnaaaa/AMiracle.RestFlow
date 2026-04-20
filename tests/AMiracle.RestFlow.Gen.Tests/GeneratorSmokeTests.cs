using System.Reflection;
using AMiracle.RestFlow.Gen.Core;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace AMiracle.RestFlow.Gen.Tests;

public class GeneratorSmokeTests
{
    private static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [Fact]
    public async Task Generates_expected_files_for_petstore()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("petstore.json"),
            Namespace = "Example.Petstore",
            ClientName = "PetstoreClient",
        };

        var result = await new Generator().GenerateAsync(cfg);

        result.Model.Services.Should().HaveCount(2);
        result.Model.Services.Select(s => s.InterfaceName).Should().Contain(new[] { "IPets", "IOwners" });

        result.Files.Select(f => f.RelativePath).Should().Contain(new[]
        {
            Path.Combine("Models", "Pet.cs"),
            Path.Combine("Models", "CreatePet.cs"),
            Path.Combine("Models", "Owner.cs"),
            Path.Combine("Models", "PetStatus.cs"),
            Path.Combine("Models", "Animal.cs"),
            Path.Combine("Models", "Dog.cs"),
            Path.Combine("Models", "Cat.cs"),
            "IPets.cs",
            "Pets.cs",
            "IOwners.cs",
            "Owners.cs",
        });
    }

    [Fact]
    public async Task Generated_source_compiles_against_AMiracle_RestFlow()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("petstore.json"),
            Namespace = "Example.Petstore",
            ClientName = "PetstoreClient",
            // JsonContext is a partial class completed by the System.Text.Json source generator at consumer
            // compile time — bare Roslyn in this test won't run source generators, so exclude it here.
            JsonContext = false,
        };

        var result = await new Generator().GenerateAsync(cfg);

        var trees = result.Files.Select(f =>
                CSharpSyntaxTree.ParseText(f.Source,
                    new CSharpParseOptions(LanguageVersion.Latest),
                    path: f.RelativePath))
            .ToList();

        var references = TrustedReferences();

        var options = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            allowUnsafe: false,
            nullableContextOptions: NullableContextOptions.Enable);

        var compilation = CSharpCompilation.Create("GeneratedAssembly", trees, references, options);

        var diagnostics = compilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        if (diagnostics.Count > 0)
        {
            var dump = string.Join("\n", diagnostics.Select(d => d.ToString()));
            Assert.Fail("Generated code failed to compile:\n" + dump);
        }
    }

    [Fact]
    public async Task Generates_field_mask_parameter_for_listPets()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("petstore.json"),
            Namespace = "Example.Petstore",
        };

        var result = await new Generator().GenerateAsync(cfg);

        var petsClient = result.Files.Single(f => f.RelativePath == "Pets.cs");
        petsClient.Source.Should().Contain("FieldMask<Pet>? fields = null");
        petsClient.Source.Should().Contain(".WithFieldMask(fields, key: \"fields\")");
    }

    [Fact]
    public async Task Emits_polymorphic_base_with_JsonDerivedType()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("petstore.json"),
            Namespace = "Example.Petstore",
        };

        var result = await new Generator().GenerateAsync(cfg);

        var animal = result.Files.Single(f => f.RelativePath == Path.Combine("Models", "Animal.cs"));
        animal.Source.Should().Contain("[JsonPolymorphic(TypeDiscriminatorPropertyName = \"kind\")]");
        animal.Source.Should().Contain("[JsonDerivedType(typeof(Dog), \"dog\")]");
        animal.Source.Should().Contain("[JsonDerivedType(typeof(Cat), \"cat\")]");
        animal.Source.Should().Contain("public abstract record Animal;");
    }

    [Fact]
    public async Task Enum_schema_emits_JsonStringEnumConverter()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("petstore.json"),
            Namespace = "Example.Petstore",
        };

        var result = await new Generator().GenerateAsync(cfg);
        var status = result.Files.Single(f => f.RelativePath == Path.Combine("Models", "PetStatus.cs"));
        status.Source.Should().Contain("[JsonConverter(typeof(JsonStringEnumConverter))]");
        status.Source.Should().Contain("public enum PetStatus");
        status.Source.Should().Contain("Available");
        status.Source.Should().Contain("Pending");
        status.Source.Should().Contain("Sold");
    }

    [Fact]
    public async Task Emits_json_serializer_context_when_enabled()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("petstore.json"),
            Namespace = "Example.Petstore",
            ClientName = "PetstoreClient",
            JsonContext = true,
        };

        var result = await new Generator().GenerateAsync(cfg);

        var ctx = result.Files.Single(f => f.RelativePath == "PetstoreClientJsonContext.cs");
        ctx.Source.Should().Contain("public partial class PetstoreClientJsonContext : JsonSerializerContext");
        ctx.Source.Should().Contain("[JsonSerializable(typeof(Pet))]");
        ctx.Source.Should().Contain("[JsonSerializable(typeof(Owner))]");
        // Collection wrapper for listPets response
        ctx.Source.Should().Contain("IReadOnlyList<Pet>");
        // Enums are not registered (they use JsonStringEnumConverter)
        ctx.Source.Should().NotContain("[JsonSerializable(typeof(PetStatus))]");
    }

    [Fact]
    public async Task Json_context_can_be_disabled()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("petstore.json"),
            Namespace = "Example.Petstore",
            ClientName = "PetstoreClient",
            JsonContext = false,
        };

        var result = await new Generator().GenerateAsync(cfg);

        result.Files.Any(f => f.RelativePath.EndsWith("JsonContext.cs", StringComparison.Ordinal)).Should().BeFalse();
    }

    [Fact]
    public async Task Non_discriminated_union_schema_is_not_emitted_and_warns()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("petstore.json"),
            Namespace = "Example.Petstore",
        };

        var result = await new Generator().GenerateAsync(cfg);

        // Component schema "Attachment" is anyOf — no record should be emitted for it.
        result.Files.Any(f => f.RelativePath == Path.Combine("Models", "Attachment.cs"))
            .Should().BeFalse();

        // Reference sites (Pet.attachment) resolve to System.Text.Json.JsonElement.
        var pet = result.Files.Single(f => f.RelativePath == Path.Combine("Models", "Pet.cs"));
        pet.Source.Should().Contain("System.Text.Json.JsonElement? Attachment");

        // Inline anyOf (Pet.extra) also resolves to JsonElement.
        pet.Source.Should().Contain("System.Text.Json.JsonElement? Extra");

        // A warning is surfaced describing the downgrade.
        result.Model.Warnings.Should().Contain(w => w.Contains("Attachment", StringComparison.Ordinal));
        result.Model.Warnings.Should().Contain(w => w.Contains("JsonElement", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Json_context_does_not_register_union_aliased_schema()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("petstore.json"),
            Namespace = "Example.Petstore",
            ClientName = "PetstoreClient",
            JsonContext = true,
        };

        var result = await new Generator().GenerateAsync(cfg);
        var ctx = result.Files.Single(f => f.RelativePath == "PetstoreClientJsonContext.cs");
        ctx.Source.Should().NotContain("typeof(Attachment)");
    }

    [Fact]
    public async Task Spec_hash_is_stable_for_identical_input()
    {
        var cfg = new GeneratorConfig { Spec = FixturePath("petstore.json"), Namespace = "Ns" };
        var a = await new Generator().GenerateAsync(cfg);
        var b = await new Generator().GenerateAsync(cfg);
        a.Model.SpecHash.Should().Be(b.Model.SpecHash);
    }

    [Fact]
    public async Task OpenApi_3_1_type_null_unions_are_lowered_to_nullable()
    {
        var cfg = new GeneratorConfig
        {
            Spec = FixturePath("minimal-3.1.json"),
            Namespace = "Example.Min31",
            ClientName = "Min31Client",
            // Optional-but-not-required fields default to nullable anyway; force required-only nullability
            // so a surviving 'null' member shows up as nullable rather than defaulted.
            Nullable = "auto",
        };

        var result = await new Generator().GenerateAsync(cfg);

        // The Thing record must be emitted with a nullable Name property (string?), driven by the
        // 3.1 `type: ["string", "null"]` construct that the shim lowers to nullable: true.
        var thing = result.Files.Single(f => f.RelativePath == Path.Combine("Models", "Thing.cs"));
        thing.Source.Should().Contain("string? Name");
        thing.Source.Should().Contain("int? Count");

        // Services + operation wiring should survive 3.1 → 3.0 rewriting.
        result.Model.Services.Select(s => s.InterfaceName).Should().Contain("IThings");
    }

    private static IReadOnlyList<MetadataReference> TrustedReferences()
    {
        var refs = new List<MetadataReference>();
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        foreach (var path in trusted)
        {
            if (string.IsNullOrEmpty(path)) continue;
            refs.Add(MetadataReference.CreateFromFile(path));
        }
        // Reference AMiracle.RestFlow explicitly via loaded assembly location.
        var restFlow = typeof(AMiracle.RestFlow.RestClient).Assembly.Location;
        if (!refs.Any(r => string.Equals((r as PortableExecutableReference)?.FilePath, restFlow, StringComparison.OrdinalIgnoreCase)))
            refs.Add(MetadataReference.CreateFromFile(restFlow));
        return refs;
    }
}
