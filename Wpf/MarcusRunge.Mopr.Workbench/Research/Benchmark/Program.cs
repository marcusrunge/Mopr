using System.Globalization;
using System.Text.Json;
using MarcusRunge.Mopr.Workbench.Research.Benchmark;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

try
{
    if (args.Contains("--compare", StringComparer.Ordinal))
        return await RunComparisonAsync(args, cancellation.Token);

    var arguments = ParseArguments(args);
    if (arguments.ContainsKey("--list-stability"))
    {
        foreach (var scenario in StabilityScenarioCatalog.Cpu) Console.WriteLine($"{scenario.ScenarioId}\t{scenario.Operation}\t{scenario.BenchmarkScenario.Width}x{scenario.BenchmarkScenario.Height}x{scenario.BenchmarkScenario.Depth}");
        return 0;
    }
    if (arguments.ContainsKey("--stability")) return await RunStabilityAsync(arguments, cancellation.Token);
    if (arguments.ContainsKey("--list"))
    {
        foreach (var scenario in BenchmarkScenarioCatalog.Create())
            Console.WriteLine($"{scenario.ScenarioId}\t{scenario.Algorithm}\t{scenario.Width}x{scenario.Height}x{scenario.Depth}");
        return 0;
    }

    if (!arguments.TryGetValue("--scenario", out var scenarioId)) throw new ArgumentException("Specify --scenario <id> or --list.");
    var selected = BenchmarkScenarioCatalog.Create().SingleOrDefault(item => item.ScenarioId == scenarioId)
        ?? throw new ArgumentException($"Unknown benchmark scenario '{scenarioId}'. Run with --list to see valid identifiers.");
    if (arguments.TryGetValue("--iterations", out var iterationText) &&
        (!int.TryParse(iterationText, NumberStyles.None, CultureInfo.InvariantCulture, out int iterations) || iterations < 1 || iterations > 1000))
        throw new ArgumentException("--iterations must be an integer from 1 to 1000.");
    if (arguments.TryGetValue("--warmup", out var warmupText) &&
        (!int.TryParse(warmupText, NumberStyles.None, CultureInfo.InvariantCulture, out int warmup) || warmup < 0 || warmup > 20))
        throw new ArgumentException("--warmup must be an integer from 0 to 20.");
    if (arguments.ContainsKey("--output") && arguments.ContainsKey("--output-directory"))
        throw new ArgumentException("Specify either --output or --output-directory, not both.");
    int? configuredIterations = arguments.TryGetValue("--iterations", out iterationText) ? int.Parse(iterationText!, CultureInfo.InvariantCulture) : null;
    int? configuredWarmup = arguments.TryGetValue("--warmup", out warmupText) ? int.Parse(warmupText!, CultureInfo.InvariantCulture) : null;
    selected = selected with
    {
        MeasuredIterations = configuredIterations ?? selected.MeasuredIterations,
        WarmupIterations = configuredWarmup ?? selected.WarmupIterations
    };
    selected.Validate();
    HardwareMetadataOverrides? overrides = null;
    if (arguments.TryGetValue("--hardware", out var hardwarePath) && hardwarePath is not null)
    {
        await using var input = File.OpenRead(hardwarePath);
        overrides = await JsonSerializer.DeserializeAsync<HardwareMetadataOverrides>(input, cancellationToken: cancellation.Token)
            ?? throw new InvalidDataException("Hardware metadata configuration must contain a JSON object.");
        overrides.Validate();
    }

    var result = await new BenchmarkRunner(overrides).RunAsync(new(selected, token => BenchmarkWorkloads.SetupAsync(selected, token)), cancellation.Token);
    string fileName = $"{selected.ScenarioId}-{result.TimestampUtc:yyyyMMddTHHmmssfffZ}.json";
    string outputPath = arguments.TryGetValue("--output", out var requestedPath) && requestedPath is not null
        ? Path.GetFullPath(requestedPath)
        : arguments.TryGetValue("--output-directory", out var outputDirectory) && outputDirectory is not null
            ? Path.Combine(Path.GetFullPath(outputDirectory), fileName)
            : Path.GetFullPath(Path.Combine("benchmark-results", fileName));
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
    await BenchmarkJson.WriteAsync(outputPath, result, CancellationToken.None);
    Console.WriteLine($"{result.Summary.SuccessfulMeasurements}/{result.Summary.RequestedMeasurements} succeeded; failures={result.Summary.FailureCount}; cancellations={result.Summary.CancellationCount}; complete={result.Summary.IsComplete}. Results: {outputPath}");
    return result.Summary.CancellationCount > 0 ? 130 : result.IsSuccessful ? 0 : 1;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Comparison cancelled.");
    return 130;
}
catch (Exception exception) when (exception is ArgumentException or IOException or InvalidDataException or JsonException or InvalidOperationException or UnauthorizedAccessException or KeyNotFoundException)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine("Usage: mopr-benchmark --list | --scenario <id> [--iterations <count>] [--warmup <count>] [--output <new-json-file> | --output-directory <directory>] [--hardware <validated-json-file>]");
    Console.Error.WriteLine("       mopr-benchmark --list-stability | --stability --scenario <stability-id> [--profile smoke|standard|extended|custom] [--cycles <count>] [--gc-mode natural|controlled-post-cleanup] [--output-directory <directory>]");
    Console.Error.WriteLine("       mopr-benchmark --compare <fileA.json> <fileB.json> --output <new-comparison.json>");
    return 2;
}

static async Task<int> RunComparisonAsync(string[] args, CancellationToken cancellationToken)
{
    var command = HardwareComparisonCommandArguments.Parse(args);
    string inputA = Path.GetFullPath(command.FileA);
    string inputB = Path.GetFullPath(command.FileB);
    string output = Path.GetFullPath(command.OutputPath);
    if (!File.Exists(inputA)) throw new FileNotFoundException("Machine A benchmark result does not exist.", inputA);
    if (!File.Exists(inputB)) throw new FileNotFoundException("Machine B benchmark result does not exist.", inputB);
    if (string.Equals(inputA, inputB, StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("Machine A and Machine B inputs must be different benchmark files.");
    if (File.Exists(output)) throw new IOException($"Comparison output already exists and will not be overwritten: {output}");
    string? outputDirectory = Path.GetDirectoryName(output);
    if (outputDirectory is null || !Directory.Exists(outputDirectory))
        throw new DirectoryNotFoundException($"Comparison output directory does not exist: {outputDirectory}");

    var resultA = await ReadComparisonInputAsync(inputA, cancellationToken);
    var resultB = await ReadComparisonInputAsync(inputB, cancellationToken);
    var comparison = HardwareComparison.Compare(resultA, resultB);
    await HardwareComparisonJson.WriteAsync(output, comparison, cancellationToken);
    Console.WriteLine($"{comparison.Category}: {comparison.CompatibilityStatus}; scenario A='{comparison.ScenarioA.ScenarioId}', B='{comparison.ScenarioB.ScenarioId}'.");
    if (comparison.Cpu?.RatioBtoA is { } ratio)
        Console.WriteLine($"RatioBtoA={ratio:G6} (B/A); {(ratio < 1 ? "machine B lower" : ratio > 1 ? "machine B higher" : "equal")} median execution time.");
    foreach (string reason in comparison.IncompatibilityReasons) Console.WriteLine($"Incompatible: {reason}");
    foreach (string limitation in comparison.MeasurementLimitations) Console.WriteLine($"Limitation: {limitation}");
    Console.WriteLine($"Comparison written: {output}");
    return comparison.CompatibilityStatus switch
    {
        "compatible" => 0,
        "incompatible" => 1,
        "insufficient-evidence" => 3,
        _ => throw new InvalidDataException($"Unknown comparison status '{comparison.CompatibilityStatus}'.")
    };
}

static async Task<BenchmarkRunResult> ReadComparisonInputAsync(string path, CancellationToken cancellationToken)
{
    await using (var stream = File.OpenRead(path))
    using (var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken))
    {
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("schemaVersion", out var schema) ||
            !schema.TryGetInt32(out int version) || version is not (1 or 2 or 3 or 4) ||
            !root.TryGetProperty("scenario", out var scenario) || scenario.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("hardware", out var hardware) || hardware.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("measurements", out var measurements) || measurements.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"Benchmark result '{path}' is missing required fields or has an unsupported schema.");
        if (version != 1 && (!root.TryGetProperty("summary", out var summary) || summary.ValueKind != JsonValueKind.Object))
            throw new InvalidDataException($"Benchmark result '{path}' is missing its required summary.");
    }

    try
    {
        return await BenchmarkJson.ReadAsync(path, cancellationToken);
    }
    catch (Exception exception) when (exception is KeyNotFoundException or NullReferenceException or InvalidOperationException)
    {
        throw new InvalidDataException($"Benchmark result '{path}' is malformed or incomplete.", exception);
    }
}

static async Task<int> RunStabilityAsync(Dictionary<string, string?> arguments, CancellationToken cancellationToken)
{
    if (!arguments.TryGetValue("--scenario", out string? scenarioId)) throw new ArgumentException("Stability runs require --scenario <stability-id>.");
    if (arguments.ContainsKey("--iterations") || arguments.ContainsKey("--warmup") || arguments.ContainsKey("--output"))
        throw new ArgumentException("Stability mode does not accept --iterations, --warmup, or --output; use --cycles and --output-directory.");
    var selected = StabilityScenarioCatalog.GetCpu(scenarioId!);
    string profile = arguments.GetValueOrDefault("--profile") ?? "standard";
    int cycles = arguments.TryGetValue("--cycles", out string? countText)
        ? int.Parse(countText!, NumberStyles.None, CultureInfo.InvariantCulture)
        : profile switch { "smoke" => 3, "standard" => 20, "extended" => 100, "custom" => throw new ArgumentException("Custom profile requires --cycles."), _ => throw new ArgumentException("Unknown execution profile.") };
    string gcMode = arguments.GetValueOrDefault("--gc-mode") ?? "natural";
    HardwareMetadataOverrides? overrides = null;
    if (arguments.TryGetValue("--hardware", out string? hardwarePath) && hardwarePath is not null)
    {
        await using var input = File.OpenRead(hardwarePath);
        overrides = await JsonSerializer.DeserializeAsync<HardwareMetadataOverrides>(input, cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("Hardware metadata configuration must contain a JSON object.");
        overrides.Validate();
    }
    var result = await new StabilityRunner(overrides).RunAsync(selected.BenchmarkScenario, cycles, gcMode,
        (_, token) => StabilityWorkloads.SetupAsync(selected, token), profile, cancellationToken);
    string outputDirectory = Path.GetFullPath(arguments.GetValueOrDefault("--output-directory") ?? "benchmark-results");
    Directory.CreateDirectory(outputDirectory);
    string path = Path.Combine(outputDirectory, $"{selected.ScenarioId}-{result.TimestampUtc:yyyyMMddTHHmmssfffZ}.json");
    await BenchmarkJson.WriteAsync(path, result, CancellationToken.None);
    Console.WriteLine($"{result.StabilityMetadata!.Value.GetProperty("successfulCycleCount").GetInt32()}/{cycles} cycles succeeded; failures={result.StabilityMetadata.Value.GetProperty("failedCycleCount").GetInt32()}; cancellations={result.StabilityMetadata.Value.GetProperty("cancelledCycleCount").GetInt32()}; complete={result.IsSuccessful}. Results: {path}");
    return result.IsSuccessful ? 0 : cancellationToken.IsCancellationRequested ? 130 : 1;
}

static Dictionary<string, string?> ParseArguments(string[] arguments)
{
    var options = new Dictionary<string, string?>(StringComparer.Ordinal);
    for (int i = 0; i < arguments.Length; i++)
    {
        string name = arguments[i];
        if (name is "--list" or "--list-stability" or "--stability")
        {
            options.Add(name, null);
            continue;
        }
        if (name is not ("--scenario" or "--output" or "--output-directory" or "--hardware" or "--iterations" or "--warmup" or "--profile" or "--cycles" or "--gc-mode"))
            throw new ArgumentException($"Unknown option '{name}'.");
        if (++i >= arguments.Length || arguments[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException($"Option '{name}' requires a value.");
        options.Add(name, arguments[i]);
    }
    if ((options.ContainsKey("--list") || options.ContainsKey("--list-stability")) && options.Count != 1) throw new ArgumentException("List options cannot be combined with other options.");
    if (options.ContainsKey("--stability") && options.ContainsKey("--list")) throw new ArgumentException("--stability cannot be combined with --list.");
    return options;
}
