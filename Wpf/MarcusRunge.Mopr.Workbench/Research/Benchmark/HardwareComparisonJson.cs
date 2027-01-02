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
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Comparison JSON must contain an object document.");
        string[] requiredProperties = ["schemaVersion", "comparedAtUtc", "machineA", "machineB", "scenarioA", "scenarioB", "category",
            "compatibilityStatus", "workloadEquivalent", "measurementProtocolEquivalent", "incompatibilityReasons", "cpu",
            "gpuCallbacks", "stability", "measurementLimitations"];
        if (requiredProperties.Any(property => !document.RootElement.TryGetProperty(property, out _)))
            throw new InvalidDataException("Comparison JSON is missing one or more required schema properties.");
        if (!document.RootElement.TryGetProperty("schemaVersion", out var schemaElement) ||
            !schemaElement.TryGetInt32(out int schemaVersion))
            throw new InvalidDataException("Comparison JSON must contain an integer schemaVersion.");
        ValidateSchema(schemaVersion);
        var result = document.RootElement.Deserialize<HardwareComparisonResult>(Options)
            ?? throw new InvalidDataException("Comparison JSON did not contain a result document.");
        ValidateDocument(result);
        return result;
    }

    private static void ValidateCpuMetrics(CpuComparisonMetrics? metrics)
    {
        if (metrics is null) return;
        if (metrics.SuccessfulMeasurementsA < 0 || metrics.SuccessfulMeasurementsB < 0 ||
            metrics.RequestedMeasurementsA < 0 || metrics.RequestedMeasurementsB < 0 ||
            metrics.CompletedMeasurementsA < 0 || metrics.CompletedMeasurementsB < 0 ||
            new[] { metrics.MedianElapsedMillisecondsA, metrics.MedianElapsedMillisecondsB,
                metrics.MedianAbsoluteDeviationMillisecondsA, metrics.MedianAbsoluteDeviationMillisecondsB }
                .Any(value => value is { } number && (!double.IsFinite(number) || number < 0)))
            throw new InvalidDataException("CPU comparison metrics contain invalid counts or non-finite/negative timing values.");
        if (metrics.RatioBtoA is { } ratio)
        {
            double? medianA = metrics.MedianElapsedMillisecondsA;
            double? medianB = metrics.MedianElapsedMillisecondsB;
            if (!double.IsFinite(ratio) || medianA is null or <= 0 || medianB is null || ratio != medianB.Value / medianA.Value)
                throw new InvalidDataException("CPU comparison ratio does not match the recorded B/A medians.");
        }
    }

    private static void ValidateSchema(int schemaVersion)
    {
        if (schemaVersion != HardwareComparison.CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported hardware comparison schema version {schemaVersion}.");
    }

    private static bool IsKnownCategory(string category)
    {
        string[] categories = category.Split("-vs-", StringSplitOptions.None);
        return categories.Length is 1 or 2 && categories.All(value => value is "legacy" or "cpu" or "gpu-callback" or "stability");
    }

    private static void ValidateDocument(HardwareComparisonResult result)
    {
        if (result.MachineA is null || result.MachineB is null || result.ScenarioA is null || result.ScenarioB is null ||
            result.IncompatibilityReasons is null || result.MeasurementLimitations is null ||
            string.IsNullOrWhiteSpace(result.Category) || result.ComparedAtUtc == default || result.ComparedAtUtc.Offset != TimeSpan.Zero ||
            string.IsNullOrWhiteSpace(result.ScenarioA.ScenarioId) || string.IsNullOrWhiteSpace(result.ScenarioA.Workload) || string.IsNullOrWhiteSpace(result.ScenarioA.Dataset) ||
            string.IsNullOrWhiteSpace(result.ScenarioB.ScenarioId) || string.IsNullOrWhiteSpace(result.ScenarioB.Workload) || string.IsNullOrWhiteSpace(result.ScenarioB.Dataset) ||
            string.IsNullOrWhiteSpace(result.MachineA.OperatingSystem) || string.IsNullOrWhiteSpace(result.MachineA.RuntimeVersion) ||
            string.IsNullOrWhiteSpace(result.MachineA.RuntimeArchitecture) || string.IsNullOrWhiteSpace(result.MachineA.BuildConfiguration) || result.MachineA.LogicalProcessorCount <= 0 ||
            string.IsNullOrWhiteSpace(result.MachineB.OperatingSystem) || string.IsNullOrWhiteSpace(result.MachineB.RuntimeVersion) ||
            string.IsNullOrWhiteSpace(result.MachineB.RuntimeArchitecture) || string.IsNullOrWhiteSpace(result.MachineB.BuildConfiguration) || result.MachineB.LogicalProcessorCount <= 0 ||
            result.IncompatibilityReasons.Any(string.IsNullOrWhiteSpace) || result.MeasurementLimitations.Any(string.IsNullOrWhiteSpace) ||
            result.CompatibilityStatus is not ("compatible" or "incompatible" or "insufficient-evidence") || !IsKnownCategory(result.Category))
            throw new InvalidDataException("Comparison document is missing required machine, scenario, timestamp, category, status, or reason data.");
        if (result.CompatibilityStatus == "compatible" &&
            (result.IncompatibilityReasons.Count != 0 || !result.WorkloadEquivalent || !result.MeasurementProtocolEquivalent ||
             result.ScenarioA != result.ScenarioB))
            throw new InvalidDataException("A compatible comparison requires equivalent scenarios and protocols and cannot contain incompatibility reasons.");
        if (result.CompatibilityStatus == "incompatible" && result.IncompatibilityReasons.Count == 0)
            throw new InvalidDataException("An incompatible comparison must contain an explicit incompatibility reason.");
        if (result.CompatibilityStatus == "insufficient-evidence" &&
            (result.IncompatibilityReasons.Count != 0 || result.MeasurementLimitations.Count == 0))
            throw new InvalidDataException("An insufficient-evidence comparison must disclose limitations and cannot contain incompatibility reasons.");
        if (result.CompatibilityStatus != "compatible" && result.Cpu?.RatioBtoA is not null)
            throw new InvalidDataException("A CPU performance ratio cannot be present without verified compatibility.");
        ValidateCpuMetrics(result.Cpu);
        if (result.GpuCallbacks is { } gpu && (gpu.AdapterA is null || gpu.AdapterB is null))
            throw new InvalidDataException("GPU comparison metadata must include both adapter records.");
        if (result.CompatibilityStatus == "compatible" && result.Category is not ("cpu" or "legacy" or "stability"))
            throw new InvalidDataException("This comparison category cannot claim verified compatibility.");
        if (result.CompatibilityStatus == "compatible" && result.Category is ("cpu" or "legacy"))
        {
            if (result.Cpu is not { MedianElapsedMillisecondsA: not null, MedianElapsedMillisecondsB: not null,
                    MedianAbsoluteDeviationMillisecondsA: not null, MedianAbsoluteDeviationMillisecondsB: not null } cpu ||
                cpu.RequestedMeasurementsA <= 0 || cpu.RequestedMeasurementsB <= 0 ||
                cpu.SuccessfulMeasurementsA != cpu.RequestedMeasurementsA || cpu.SuccessfulMeasurementsB != cpu.RequestedMeasurementsB ||
                cpu.CompletedMeasurementsA != cpu.RequestedMeasurementsA || cpu.CompletedMeasurementsB != cpu.RequestedMeasurementsB)
                throw new InvalidDataException("A compatible CPU comparison requires complete timing metrics and successful measurements.");
        }
        if (result.CompatibilityStatus == "compatible" && result.Category == "gpu-callback")
            throw new InvalidDataException("GPU callback comparisons cannot claim verified protocol equivalence because schema v3 omits requested timing configuration.");
        if (result.CompatibilityStatus == "compatible" && result.Category == "stability" && !HasCompleteStabilityMetrics(result.Stability))
            throw new InvalidDataException("A compatible stability comparison must contain complete cycle, cleanup, and post-cleanup growth metrics.");
    }

    private static bool HasCompleteStabilityMetrics(StabilityComparisonMetrics? metrics)
    {
        if (metrics is null || !IsValidStabilityProfile(metrics.ExecutionProfileA, metrics.RequestedCyclesA) ||
            metrics.ExecutionProfileA != metrics.ExecutionProfileB || metrics.RequestedCyclesA is not > 0 || metrics.RequestedCyclesA != metrics.RequestedCyclesB ||
            metrics.CompletedCyclesA != metrics.RequestedCyclesA || metrics.CompletedCyclesB != metrics.RequestedCyclesB ||
            metrics.SuccessfulCyclesA != metrics.RequestedCyclesA || metrics.SuccessfulCyclesB != metrics.RequestedCyclesB ||
            metrics.FailedCyclesA != 0 || metrics.FailedCyclesB != 0 || metrics.CancelledCyclesA != 0 || metrics.CancelledCyclesB != 0 ||
            metrics.GarbageCollectionModeA is not ("natural" or "controlled-post-cleanup") ||
            metrics.GarbageCollectionModeA != metrics.GarbageCollectionModeB ||
            metrics.PostCleanupManagedHeapMethodA != metrics.PostCleanupManagedHeapMethodB ||
            metrics.PostCleanupPrivateMemoryMethodA != metrics.PostCleanupPrivateMemoryMethodB)
            return false;

        return GrowthMetricsComplete(metrics.PostCleanupManagedHeapGrowthBytesA, metrics.PostCleanupManagedHeapInitialBytesA,
                   metrics.PostCleanupManagedHeapFinalBytesA, metrics.PostCleanupManagedHeapMeasurementCountA,
                   metrics.ManagedHeapTheilSenGrowthBytesPerCycleA, metrics.PostCleanupManagedHeapMethodA, metrics.RequestedCyclesA.Value) &&
               GrowthMetricsComplete(metrics.PostCleanupManagedHeapGrowthBytesB, metrics.PostCleanupManagedHeapInitialBytesB,
                   metrics.PostCleanupManagedHeapFinalBytesB, metrics.PostCleanupManagedHeapMeasurementCountB,
                   metrics.ManagedHeapTheilSenGrowthBytesPerCycleB, metrics.PostCleanupManagedHeapMethodB, metrics.RequestedCyclesB!.Value) &&
               GrowthMetricsComplete(metrics.PostCleanupPrivateMemoryGrowthBytesA, metrics.PostCleanupPrivateMemoryInitialBytesA,
                   metrics.PostCleanupPrivateMemoryFinalBytesA, metrics.PostCleanupPrivateMemoryMeasurementCountA,
                   metrics.PrivateMemoryTheilSenGrowthBytesPerCycleA, metrics.PostCleanupPrivateMemoryMethodA, metrics.RequestedCyclesA.Value) &&
               GrowthMetricsComplete(metrics.PostCleanupPrivateMemoryGrowthBytesB, metrics.PostCleanupPrivateMemoryInitialBytesB,
                   metrics.PostCleanupPrivateMemoryFinalBytesB, metrics.PostCleanupPrivateMemoryMeasurementCountB,
                   metrics.PrivateMemoryTheilSenGrowthBytesPerCycleB, metrics.PostCleanupPrivateMemoryMethodB, metrics.RequestedCyclesB!.Value);
    }

    private static bool IsValidStabilityProfile(string? profile, int? cycles) => profile switch
    {
        "smoke" => cycles == 3,
        "standard" => cycles == 20,
        "extended" => cycles == 100,
        "custom" => cycles is > 0 and <= 1000,
        _ => false
    };

    private static bool GrowthMetricsComplete(long? growth, long? initial, long? final, int? count,
        double? theilSen, string? method, int requestedCycles) =>
        growth is { } delta && initial is { } first and >= 0 && final is { } last and >= 0 &&
        (decimal)last - first == delta && count == requestedCycles && count >= 3 &&
        theilSen is { } slope && double.IsFinite(slope) && !string.IsNullOrWhiteSpace(method);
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
