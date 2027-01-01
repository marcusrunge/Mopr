using System.Text.Json;
using System.Text.Json.Serialization;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public static class HardwareComparisonJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.Strict
    };

    public static async Task WriteAsync(string path, HardwareComparisonResult result, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(result);
        ValidateSchema(result.SchemaVersion);
        ValidateDocument(result);
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await JsonSerializer.SerializeAsync(stream, result, Options, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync("\n"u8.ToArray(), cancellationToken).ConfigureAwait(false);
    }

    public static async Task<HardwareComparisonResult> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("schemaVersion", out var schemaElement) ||
            !schemaElement.TryGetInt32(out int schemaVersion))
            throw new InvalidDataException("Comparison JSON must contain an integer schemaVersion.");
        ValidateSchema(schemaVersion);
        var result = document.RootElement.Deserialize<HardwareComparisonResult>(Options)
            ?? throw new InvalidDataException("Comparison JSON did not contain a result document.");
        ValidateDocument(result);
        return result;
    }

    private static void ValidateSchema(int schemaVersion)
    {
        if (schemaVersion != HardwareComparison.CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported hardware comparison schema version {schemaVersion}.");
    }

    private static void ValidateDocument(HardwareComparisonResult result)
    {
        if (result.MachineA is null || result.MachineB is null || result.ScenarioA is null || result.ScenarioB is null ||
            result.IncompatibilityReasons is null || result.MeasurementLimitations is null ||
            string.IsNullOrWhiteSpace(result.Category) ||
            result.CompatibilityStatus is not ("compatible" or "incompatible"))
            throw new InvalidDataException("Comparison document is missing required machine, scenario, category, status, or reason data.");
        if (result.CompatibilityStatus == "compatible" && result.IncompatibilityReasons.Count != 0)
            throw new InvalidDataException("A compatible comparison cannot contain incompatibility reasons.");
        if (result.CompatibilityStatus == "incompatible" && result.IncompatibilityReasons.Count == 0)
            throw new InvalidDataException("An incompatible comparison must contain an explicit incompatibility reason.");
        if (result.Cpu?.RatioBtoA is { } ratio && !double.IsFinite(ratio))
            throw new InvalidDataException("Comparison ratio must be finite when present.");
    }
}

public sealed record HardwareComparisonCommandArguments(string FileA, string FileB, string OutputPath)
{
    public static HardwareComparisonCommandArguments Parse(string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        string? fileA = null, fileB = null, outputPath = null;
        for (int index = 0; index < arguments.Length; index++)
        {
            switch (arguments[index])
            {
                case "--compare":
                    if (fileA is not null) throw new ArgumentException("Specify --compare only once.");
                    if (index + 2 >= arguments.Length || arguments[index + 1].StartsWith("--", StringComparison.Ordinal) ||
                        arguments[index + 2].StartsWith("--", StringComparison.Ordinal))
                        throw new ArgumentException("--compare requires exactly two input file paths.");
                    fileA = arguments[++index];
                    fileB = arguments[++index];
                    break;
                case "--output":
                    if (outputPath is not null) throw new ArgumentException("Specify --output only once.");
                    if (++index >= arguments.Length || arguments[index].StartsWith("--", StringComparison.Ordinal))
                        throw new ArgumentException("--output requires a comparison file path.");
                    outputPath = arguments[index];
                    break;
                default:
                    throw new ArgumentException($"Unknown comparison option '{arguments[index]}'.");
            }
        }
        if (fileA is null || fileB is null || outputPath is null)
            throw new ArgumentException("Comparison requires --compare <fileA.json> <fileB.json> --output <comparison.json>.");
        return new(fileA, fileB, outputPath);
    }
}
