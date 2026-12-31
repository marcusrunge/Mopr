using System.Text.Json;
using System.Text.Json.Serialization;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public static class BenchmarkJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static async Task WriteAsync(string path, BenchmarkRunResult result, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(result);
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await JsonSerializer.SerializeAsync(stream, result, Options, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync("\n"u8.ToArray(), cancellationToken).ConfigureAwait(false);
    }

    public static async Task<BenchmarkRunResult> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        int schemaVersion = document.RootElement.GetProperty("schemaVersion").GetInt32();
        if (schemaVersion is not (1 or 2 or 3 or 4)) throw new InvalidDataException($"Unsupported benchmark result schema version {schemaVersion}.");
        var result = document.RootElement.Deserialize<BenchmarkRunResult>(Options)
            ?? throw new InvalidDataException("Benchmark result JSON did not contain a run record.");
        if (schemaVersion == 1)
        {
            var summary = MeasurementSummary.From(result.Measurements, result.Scenario.MeasuredIterations);
            result = result with { Summary = summary, IsSuccessful = summary.IsComplete };
        }
        return result;
    }
}
