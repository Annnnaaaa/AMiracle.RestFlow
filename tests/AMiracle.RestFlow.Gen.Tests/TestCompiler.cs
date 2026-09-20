using AMiracle.RestFlow.Gen.Core.Emit;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AMiracle.RestFlow.Gen.Tests;

/// <summary>Compiles emitted sources against the real AMiracle.RestFlow assembly.</summary>
internal static class TestCompiler
{
    public static IReadOnlyList<Diagnostic> Compile(IEnumerable<EmittedFile> files, params (string Path, string Source)[] extraSources)
    {
        var trees = files
            .Select(f => CSharpSyntaxTree.ParseText(f.Source, ParseOptions, path: f.RelativePath))
            .Concat(extraSources.Select(e => CSharpSyntaxTree.ParseText(e.Source, ParseOptions, path: e.Path)))
            .ToList();

        var options = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            allowUnsafe: false,
            nullableContextOptions: NullableContextOptions.Enable);

        var compilation = CSharpCompilation.Create("GeneratedAssembly", trees, TrustedReferences(), options);

        return compilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
    }

    public static string Dump(IReadOnlyList<Diagnostic> diagnostics)
        => string.Join("\n", diagnostics.Select(d => d.ToString()));

    private static CSharpParseOptions ParseOptions { get; } = new(LanguageVersion.Latest);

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
        var restFlow = typeof(RestFlow.RestClient).Assembly.Location;
        if (!refs.Any(r => string.Equals((r as PortableExecutableReference)?.FilePath, restFlow, StringComparison.OrdinalIgnoreCase)))
            refs.Add(MetadataReference.CreateFromFile(restFlow));
        return refs;
    }
}
