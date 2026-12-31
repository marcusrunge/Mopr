using System.Diagnostics;
using System.Text.Json;
using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public sealed record StabilityMemoryObservation(
    DateTimeOffset TimestampUtc,
    long? ManagedHeapBytes,
    long? GcHeapSizeBytes,
    long? GcCommittedBytes,
    long? GcFragmentedBytes,
    long? TotalAllocatedBytes,
    int Gen0Collections,
    int Gen1Collections,
    int Gen2Collections,
    long? ProcessWorkingSetBytes,
    long? ProcessPrivateMemoryBytes,
    long? ProcessPeakWorkingSetBytes);

public sealed record StabilityCycleRecord(
    int Cycle,
    string Status,
    DateTimeOffset StartedUtc,
    DateTimeOffset CompletedUtc,
    double? SetupElapsedMilliseconds,
    double? OperationElapsedMilliseconds,
    double? CleanupElapsedMilliseconds,
    StabilityMemoryObservation BeforeCycle,
    StabilityMemoryObservation? AfterExecution,
    StabilityMemoryObservation AfterCleanup,
    bool ForcedFullGcRequested,
    BenchmarkOutput? Output,
    string? FailureCategory,
    string? FailureType,
    string? FailureMessage,
    IReadOnlyList<string> CleanupFailures,
    JsonElement? SessionMetadata = null);

public sealed record ResourceGrowthStatistics(
    long? InitialBytes,
    long? FinalBytes,
    long? MinimumBytes,
    long? MaximumBytes,
    long? MedianBytes,
    long? AbsoluteGrowthBytes,
    double? RelativeGrowthPercent,
    double? TheilSenGrowthBytesPerCycle,
    int MeasurementCount,
    string Classification,
    string Method);

public sealed record StabilityRunMetadata(
    string ExecutionProfile,
    int RequestedCycleCount,
    int CompletedCycleCount,
    int SuccessfulCycleCount,
    int FailedCycleCount,
    int CancelledCycleCount,
    string GarbageCollectionMode,
    string GarbageCollectionMethodology,
    IReadOnlyList<StabilityCycleRecord> Cycles,
    ResourceGrowthStatistics PostCleanupManagedHeap,
    ResourceGrowthStatistics PostCleanupGcHeap,
    ResourceGrowthStatistics PostCleanupGcCommitted,
    ResourceGrowthStatistics PostCleanupTotalAllocatedBytes,
    ResourceGrowthStatistics PostCleanupProcessPrivateMemory,
    ResourceGrowthStatistics PostCleanupProcessWorkingSet,
    bool IsComplete,
    IReadOnlyList<string> MeasurementLimitations);

public static class ResourceGrowthAnalyzer
{
    public static ResourceGrowthStatistics Analyze(IEnumerable<long?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var indexed = values.Select((value, index) => (value, index)).Where(item => item.value.HasValue).ToArray();
        if (indexed.Length == 0)
            return new(null, null, null, null, null, null, null, null, 0, "measurement-unavailable", "Theil-Sen median of pairwise slopes; no available samples.");

        long[] observed = indexed.Select(item => item.value!.Value).ToArray();
        long initial = observed[0];
        long final = observed[^1];
        long[] ordered = observed.Order().ToArray();
        long median = Median(ordered);
        double[] slopes = [];
        if (indexed.Length >= 3)
        {
            var candidates = new List<double>();
            for (int first = 0; first < indexed.Length - 1; first++)
            for (int second = first + 1; second < indexed.Length; second++)
            {
                int cycleDelta = indexed[second].index - indexed[first].index;
                if (cycleDelta > 0) candidates.Add((double)(indexed[second].value!.Value - indexed[first].value!.Value) / cycleDelta);
            }
            slopes = candidates.Order().ToArray();
        }
        double? slope = slopes.Length == 0 ? null : Median(slopes);
        string classification = indexed.Length < 3 ? "inconclusive" : slope > 0 ? "growth-observed" : "stable";
        long? absoluteGrowth = (long)final - initial;
        double? relativeGrowth = initial == 0 ? null : (double)absoluteGrowth.Value / initial * 100;
        return new(initial, final, ordered[0], ordered[^1], median, absoluteGrowth, relativeGrowth, slope,
            indexed.Length, classification, "Theil-Sen median pairwise slope over post-cleanup samples; descriptive trend only, not a leak threshold.");
    }

    private static long Median(long[] sorted)
    {
        int middle = sorted.Length / 2;
        return (sorted.Length & 1) == 1 ? sorted[middle] : sorted[middle - 1] + (sorted[middle] - sorted[middle - 1]) / 2;
    }

    private static double Median(double[] sorted)
    {
        int middle = sorted.Length / 2;
        return (sorted.Length & 1) == 1 ? sorted[middle] : sorted[middle - 1] + (sorted[middle] - sorted[middle - 1]) / 2;
    }
}

public sealed class StabilityRunner
{
    private static readonly SemaphoreSlim ProcessMeasurementGate = new(1, 1);
    private static readonly string[] MeasurementLimitations =
    [
        "Managed heap is a live-runtime observation, not total process memory; total allocated bytes are process-lifetime cumulative.",
        "Working set and private bytes are process-wide snapshots that include unrelated runtime, OS, driver, and background effects; peak working set is process-lifetime high-water data.",
        "GC heap size, committed bytes, and fragmentation are runtime-reported snapshots and do not identify retained objects or native/GPU allocations.",
        "Theil-Sen slope is a descriptive trend only. Positive growth does not prove a leak; non-positive growth does not prove leak freedom.",
        "GPU-wide telemetry is not process-specific VRAM. Weak-reference diagnostics do not prove native graphics resource release."
    ];

    private readonly HardwareMetadata hardware;

    public StabilityRunner(HardwareMetadataOverrides? hardwareOverrides = null) => hardware = HardwareMetadata.Collect(hardwareOverrides);

    public async Task<BenchmarkRunResult> RunAsync(
        BenchmarkScenario scenario,
        int cycles,
        string garbageCollectionMode,
        Func<int, CancellationToken, ValueTask<BenchmarkSession>> setupCycleAsync,
        string executionProfile = "custom",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(setupCycleAsync);
        scenario.Validate();
        if (cycles is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(cycles), "Cycle count must be between 1 and 1000.");
        if (garbageCollectionMode is not ("natural" or "controlled-post-cleanup")) throw new ArgumentException("GC mode must be natural or controlled-post-cleanup.", nameof(garbageCollectionMode));
        if (executionProfile is not ("smoke" or "standard" or "extended" or "custom")) throw new ArgumentException("Unknown execution profile.", nameof(executionProfile));
        int? profileCycles = executionProfile switch { "smoke" => 3, "standard" => 20, "extended" => 100, _ => null };
        if (profileCycles.HasValue && cycles != profileCycles.Value) throw new ArgumentException($"The {executionProfile} profile requires exactly {profileCycles.Value} cycles.", nameof(cycles));
        if (executionProfile == "custom" && cycles is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(cycles));
        DateTimeOffset runTimestamp = DateTimeOffset.UtcNow;
        try { await ProcessMeasurementGate.WaitAsync(cancellationToken).ConfigureAwait(false); }
        catch (OperationCanceledException exception)
        {
            var before = Capture();
            var after = Capture();
            var record = new StabilityCycleRecord(1, "cancelled", runTimestamp, DateTimeOffset.UtcNow, null, null, null,
                before, null, after, false, null, "cancellation", exception.GetType().FullName, exception.Message, []);
            return BuildResult(scenario, runTimestamp, [FailureMeasurement(1, exception)], [record], cycles, garbageCollectionMode, executionProfile);
        }

        try
        {
            var measurements = new List<BenchmarkMeasurement>(cycles);
            var cycleRecords = new List<StabilityCycleRecord>(cycles);
            BenchmarkOutput? expectedOutput = null;
            for (int cycle = 1; cycle <= cycles; cycle++)
            {
                DateTimeOffset started = DateTimeOffset.UtcNow;
                StabilityMemoryObservation before = Capture();
                StabilityMemoryObservation? afterExecution = null;
                StabilityMemoryObservation? afterCleanup = null;
                BenchmarkSession? session = null;
                JsonElement? sessionMetadata = null;
                BenchmarkOutput? output = null;
                Exception? failure = null;
                var cleanupFailures = new List<string>();
                double? setupMilliseconds = null;
                double? operationMilliseconds = null;
                double? cleanupMilliseconds = null;

                var setupTimer = Stopwatch.StartNew();
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    session = await setupCycleAsync(cycle, cancellationToken).ConfigureAwait(false)
                        ?? throw new InvalidOperationException("Stability setup returned no session.");
                }
                catch (Exception exception) { failure = exception; }
                finally { setupTimer.Stop(); setupMilliseconds = setupTimer.Elapsed.TotalMilliseconds; }

                if (session is not null)
                {
                    var operationTimer = Stopwatch.StartNew();
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        output = await session.ExecuteAsync(cancellationToken).ConfigureAwait(false)
                            ?? throw new InvalidOperationException("Stability operation returned no result.");
                        output = await session.ValidateOutputAsync(output, cancellationToken).ConfigureAwait(false)
                            ?? throw new InvalidOperationException("Stability result validation returned no result.");
                        if (output.ValidationPassed == false) throw new InvalidDataException(output.ValidationMessage ?? "Stability result validation failed.");
                        if (expectedOutput is null) expectedOutput = output;
                        else ValidateCycleOutput(expectedOutput, output, cycle);
                    }
                    catch (Exception exception) { failure ??= exception; }
                    finally { operationTimer.Stop(); operationMilliseconds = operationTimer.Elapsed.TotalMilliseconds; }
                    afterExecution = Capture();

                    var cleanupTimer = Stopwatch.StartNew();
                    try { await session.DisposeAsync().ConfigureAwait(false); }
                    catch (Exception exception)
                    {
                        cleanupFailures.Add(exception.Message);
                        failure ??= exception;
                    }
                    finally { cleanupTimer.Stop(); cleanupMilliseconds = cleanupTimer.Elapsed.TotalMilliseconds; }
                    try { if (session.GpuMetadata is { } metadata) sessionMetadata = metadata; }
                    catch (Exception exception)
                    {
                        cleanupFailures.Add($"Session metadata collection: {exception.Message}");
                        failure ??= exception;
                    }
                    session = null;
                }
                else
                {
                    afterExecution = Capture();
                }

                bool forceGc = garbageCollectionMode == "controlled-post-cleanup";
                if (forceGc)
                {
                    try
                    {
                        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
                        GC.WaitForPendingFinalizers();
                        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
                    }
                    catch (Exception exception)
                    {
                        cleanupFailures.Add($"Controlled GC diagnostic: {exception.Message}");
                        failure ??= exception;
                    }
                }
                afterCleanup = Capture();

                string status = failure switch
                {
                    OperationCanceledException => "cancelled",
                    null => "succeeded",
                    _ => "failed"
                };
                string? failureCategory = failure switch
                {
                    OperationCanceledException => "cancellation",
                    MeshBudgetExceededException => "resource-budget-rejection",
                    OutOfMemoryException => "resource-exhaustion",
                    _ => failure is null ? null : "unexpected-failure"
                };
                var record = new StabilityCycleRecord(cycle, status, started, DateTimeOffset.UtcNow, setupMilliseconds,
                    operationMilliseconds, cleanupMilliseconds, before, afterExecution, afterCleanup, forceGc, output,
                    failureCategory, failure?.GetType().FullName, failure?.Message, cleanupFailures,
                    sessionMetadata);
                sessionMetadata = null;
                cycleRecords.Add(record);
                measurements.Add(ToMeasurement(record));
                if (failure is OperationCanceledException || cancellationToken.IsCancellationRequested) break;
            }
            return BuildResult(scenario, runTimestamp, measurements, cycleRecords, cycles, garbageCollectionMode, executionProfile);
        }
        finally { ProcessMeasurementGate.Release(); }
    }

    private BenchmarkRunResult BuildResult(BenchmarkScenario scenario, DateTimeOffset timestamp,
        List<BenchmarkMeasurement> measurements, List<StabilityCycleRecord> cycles, int requestedCycles,
        string gcMode, string profile)
    {
        var summary = MeasurementSummary.From(measurements, requestedCycles);
        int successes = cycles.Count(cycle => cycle.Status == "succeeded" && cycle.CleanupFailures.Count == 0);
        int failed = cycles.Count(cycle => cycle.Status == "failed" || cycle.CleanupFailures.Count != 0);
        int cancelled = cycles.Count(cycle => cycle.Status == "cancelled");
        bool complete = cycles.Count == requestedCycles && successes == requestedCycles && failed == 0 && cancelled == 0;
        var metadata = new StabilityRunMetadata(profile, requestedCycles, cycles.Count, successes, failed, cancelled,
            gcMode, gcMode == "natural" ? "No explicit collection is requested between cycles." :
                "After session disposal and strong-reference release, request a blocking compacting full collection, wait for finalizers, then request one additional full collection before the post-cleanup sample.",
            cycles,
            ResourceGrowthAnalyzer.Analyze(cycles.Select(cycle => cycle.AfterCleanup.ManagedHeapBytes)),
            ResourceGrowthAnalyzer.Analyze(cycles.Select(cycle => cycle.AfterCleanup.GcHeapSizeBytes)),
            ResourceGrowthAnalyzer.Analyze(cycles.Select(cycle => cycle.AfterCleanup.GcCommittedBytes)),
            ResourceGrowthAnalyzer.Analyze(cycles.Select(cycle => cycle.AfterCleanup.TotalAllocatedBytes)),
            ResourceGrowthAnalyzer.Analyze(cycles.Select(cycle => cycle.AfterCleanup.ProcessPrivateMemoryBytes)),
            ResourceGrowthAnalyzer.Analyze(cycles.Select(cycle => cycle.AfterCleanup.ProcessWorkingSetBytes)),
            complete, MeasurementLimitations);
        return new(4, timestamp, hardware.BuildConfiguration, hardware, scenario, null, measurements, summary, complete,
            StabilityMetadata: JsonSerializer.SerializeToElement(metadata, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }

    private static void ValidateCycleOutput(BenchmarkOutput expected, BenchmarkOutput actual, int cycle)
    {
        if (expected.Width != actual.Width || expected.Height != actual.Height || expected.VertexCount != actual.VertexCount ||
            expected.TriangleCount != actual.TriangleCount || expected.EstimatedMeshBytes != actual.EstimatedMeshBytes ||
            expected.VoxelCount != actual.VoxelCount || expected.PixelCount != actual.PixelCount ||
            expected.FingerprintAlgorithm != actual.FingerprintAlgorithm || expected.ContentFingerprint != actual.ContentFingerprint)
            throw new InvalidDataException($"Stability cycle {cycle} produced a different result shape or deterministic fingerprint.");
    }

    private static BenchmarkMeasurement ToMeasurement(StabilityCycleRecord record)
    {
        var before = record.BeforeCycle;
        var after = record.AfterExecution ?? record.AfterCleanup;
        var status = record.Status switch
        {
            "succeeded" when record.CleanupFailures.Count == 0 => MeasurementStatus.Succeeded,
            "cancelled" => MeasurementStatus.Cancelled,
            _ => MeasurementStatus.Failed
        };
        return new("measured", record.Cycle, status, record.OperationElapsedMilliseconds,
            before.ManagedHeapBytes, after.ManagedHeapBytes, Difference(after.ManagedHeapBytes, before.ManagedHeapBytes),
            after.ProcessWorkingSetBytes, after.ProcessPrivateMemoryBytes, after.ProcessPeakWorkingSetBytes,
            after.Gen0Collections - before.Gen0Collections, after.Gen1Collections - before.Gen1Collections,
            after.Gen2Collections - before.Gen2Collections, record.Output, record.FailureType, record.FailureMessage,
            before.ProcessWorkingSetBytes, Difference(after.ProcessWorkingSetBytes, before.ProcessWorkingSetBytes),
            before.ProcessPrivateMemoryBytes, Difference(after.ProcessPrivateMemoryBytes, before.ProcessPrivateMemoryBytes));
    }

    private static BenchmarkMeasurement FailureMeasurement(int cycle, Exception exception) => new("measured", cycle,
        MeasurementStatus.Cancelled, null, null, null, null, null, null, null, null, null, null, null,
        exception.GetType().FullName, exception.Message);

    private static StabilityMemoryObservation Capture()
    {
        long? workingSet = null, privateBytes = null, peakWorkingSet = null;
        try
        {
            using var process = Process.GetCurrentProcess();
            process.Refresh();
            workingSet = process.WorkingSet64;
            privateBytes = process.PrivateMemorySize64;
            peakWorkingSet = process.PeakWorkingSet64;
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        var gc = GC.GetGCMemoryInfo();
        return new(DateTimeOffset.UtcNow, GC.GetTotalMemory(forceFullCollection: false), gc.HeapSizeBytes,
            gc.TotalCommittedBytes, gc.FragmentedBytes, GC.GetTotalAllocatedBytes(precise: false),
            GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), workingSet, privateBytes, peakWorkingSet);
    }

    private static long? Difference(long? after, long? before) => after.HasValue && before.HasValue ? after.Value - before.Value : null;
}
