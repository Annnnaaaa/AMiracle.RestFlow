using AMiracle.RestFlow.Gen.Core;
using AMiracle.RestFlow.Gen.Core.Emit;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Gen.Tests;

/// <summary>
/// Byte-for-byte snapshot of every emitter's output against pinned goldens on disk.
/// When a generator change is intentional, re-run the suite with environment variable
/// <c>GOLDEN_UPDATE=1</c> to rewrite the committed goldens, then inspect the diff.
/// </summary>
public class GoldenFileTests
{
    private const string GoldenDirName = "Goldens";

    [Theory]
    [InlineData("petstore.json", "Example.Petstore", "PetstoreClient", "petstore")]
    [InlineData("operation-shapes.json", "Example.Shapes", "OrdersClient", "operation-shapes")]
    [InlineData("parameters.json", "Example.Params", "ParamsClient", "parameters")]
    public async Task Emission_matches_goldens(string fixture, string ns, string clientName, string goldenDir)
    {
        var cfg = new GeneratorConfig
        {
            Spec = Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture),
            Namespace = ns,
            ClientName = clientName,
            JsonContext = true,
        };

        var result = await new Generator().GenerateAsync(cfg);

        var goldenRoot = Path.Combine(AppContext.BaseDirectory, "Fixtures", GoldenDirName, goldenDir);
        var sourceGoldenRoot = ResolveSourceGoldenRoot(goldenDir);

        if (Environment.GetEnvironmentVariable("GOLDEN_UPDATE") == "1")
        {
            // Regenerate goldens in both the source tree (for git) and bin output (for this test pass).
            RewriteGoldens(sourceGoldenRoot, result.Files);
            RewriteGoldens(goldenRoot, result.Files);
            return;
        }

        Directory.Exists(goldenRoot).Should().BeTrue(
            $"goldens must be materialized at {goldenRoot} — re-run with GOLDEN_UPDATE=1");

        var mismatches = new List<string>();
        foreach (var file in result.Files)
        {
            var goldenPath = Path.Combine(goldenRoot, file.RelativePath);
            if (!File.Exists(goldenPath))
            {
                mismatches.Add($"MISSING GOLDEN: {file.RelativePath}");
                continue;
            }
            var expected = Normalize(File.ReadAllText(goldenPath));
            var actual = Normalize(file.Source);
            if (!string.Equals(expected, actual, StringComparison.Ordinal))
                mismatches.Add($"DIFFERS: {file.RelativePath}");
        }

        // Also detect orphan goldens (file removed from generator output).
        var emitted = result.Files.Select(f => NormalizePath(f.RelativePath)).ToHashSet(StringComparer.Ordinal);
        foreach (var gf in Directory.EnumerateFiles(goldenRoot, "*", SearchOption.AllDirectories))
        {
            var rel = NormalizePath(Path.GetRelativePath(goldenRoot, gf));
            if (!emitted.Contains(rel))
                mismatches.Add($"ORPHAN GOLDEN: {rel}");
        }

        mismatches.Should().BeEmpty(
            "snapshot drift detected — re-run with GOLDEN_UPDATE=1 after verifying the diff is intentional");
    }

    private static void RewriteGoldens(string root, IReadOnlyList<EmittedFile> files)
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
        Directory.CreateDirectory(root);
        foreach (var f in files)
        {
            var path = Path.Combine(root, f.RelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, f.Source);
        }
    }

    private static string ResolveSourceGoldenRoot(string subdir)
    {
        // Walk up from the test bin directory until we find the project's Fixtures directory.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "AMiracle.RestFlow.Gen.Tests.csproj");
            if (File.Exists(candidate))
                return Path.Combine(dir.FullName, "Fixtures", GoldenDirName, subdir);
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate AMiracle.RestFlow.Gen.Tests project root from " + AppContext.BaseDirectory);
    }

    private static string Normalize(string s) => s.Replace("\r\n", "\n");
    private static string NormalizePath(string p) => p.Replace('\\', '/');
}
