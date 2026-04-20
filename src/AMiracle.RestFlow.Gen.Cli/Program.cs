using System.Text.Json;
using AMiracle.RestFlow.Gen.Core;

namespace AMiracle.RestFlow.Gen.Cli;

internal static class Program
{
    private const string Usage = """
        restflow-gen — generate a typed REST client from an OpenAPI document.

        Usage:
          restflow-gen --config <path>
          restflow-gen --spec <path|url> --output <dir> --namespace <ns> [--client-name <name>]

        Options:
          --config         Path to a restflow-gen.json configuration file.
          --spec           OpenAPI document (local path or http(s) URL).
          --output         Output directory (default: ./Generated).
          --namespace      Root C# namespace for emitted code (default: Generated).
          --client-name    Aggregate client class name (default: Client).
          --field-mask-key Query key used for FieldMask parameters (default: fields).
          -h, --help       Show this message.
        """;

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            Console.WriteLine(Usage);
            return 0;
        }

        try
        {
            var config = await LoadConfigAsync(args).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(config.Spec))
            {
                Console.Error.WriteLine("error: --spec (or spec in config file) is required.");
                return 2;
            }

            var gen = new Generator();
            var result = await gen.GenerateToDiskAsync(config, config.Output).ConfigureAwait(false);

            Console.WriteLine($"Generated {result.Files.Count} file(s) for \"{result.Model.Title ?? "(untitled)"}\" v{result.Model.Version ?? "?"}");
            Console.WriteLine($"  spec: {config.Spec}");
            Console.WriteLine($"  spec sha256: {result.Model.SpecHash}");
            Console.WriteLine($"  output: {Path.GetFullPath(config.Output)}");
            Console.WriteLine($"  services: {result.Model.Services.Count}, schemas: {result.Model.Schemas.Count}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }

    private static async Task<GeneratorConfig> LoadConfigAsync(string[] args)
    {
        GeneratorConfig config = new();
        string? configPath = null;

        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i];
            string Next() => i + 1 < args.Length ? args[++i]
                : throw new ArgumentException($"Missing value for {a}.");

            switch (a)
            {
                case "--config": configPath = Next(); break;
                case "--spec": config.Spec = Next(); break;
                case "--output": config.Output = Next(); break;
                case "--namespace": config.Namespace = Next(); break;
                case "--client-name": config.ClientName = Next(); break;
                case "--field-mask-key": config.FieldMaskKey = Next(); break;
                default:
                    throw new ArgumentException($"Unknown option: {a}");
            }
        }

        if (configPath is not null)
        {
            await using var fs = File.OpenRead(configPath);
            config = await JsonSerializer.DeserializeAsync<GeneratorConfig>(fs, new JsonSerializerOptions(JsonSerializerDefaults.Web))
                     ?? throw new InvalidOperationException($"Empty or invalid config: {configPath}");
        }

        return config;
    }
}
