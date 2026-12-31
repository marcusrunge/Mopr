using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using MarcusRunge.Mopr.Workbench.Research.Benchmark.Properties;
using MarcusRunge.Toolbox.Localization.Core;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

[TypeConverter(typeof(EnumDescriptionTypeConverter))]
public enum MeasurementStatus
{
    [LocalizedDescription("MeasurementStatus_Succeeded", typeof(Resources))]
    Succeeded = 0,
    [LocalizedDescription("MeasurementStatus_Failed", typeof(Resources))]
    Failed = 1,
    [LocalizedDescription("MeasurementStatus_Cancelled", typeof(Resources))]
    Cancelled = 2
}

public sealed record BenchmarkOutput(
    int? Width = null,
    int? Height = null,
    int? VertexCount = null,
    int? TriangleCount = null,
    long? EstimatedMeshBytes = null,
    long? VoxelCount = null,
    long? PixelCount = null,
    string? FingerprintAlgorithm = null,
    string? ContentFingerprint = null,
    IReadOnlyList<double>? SelectedSamples = null,
    bool? ValidationPassed = null,
    string? ValidationMessage = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? GpuDetails = null);

public sealed record BenchmarkMeasurement(
    string Phase,
    int? Iteration,
    MeasurementStatus Status,
    double? ElapsedMilliseconds,
    long? ManagedHeapBeforeBytes,
    long? ManagedHeapAfterBytes,
    long? ManagedHeapDeltaBytes,
    long? ProcessWorkingSetBytes,
    long? ProcessPrivateMemoryBytes,
    long? ProcessPeakWorkingSetBytes,
    int? Gen0Collections,
    int? Gen1Collections,
    int? Gen2Collections,
    BenchmarkOutput? Output,
    string? FailureType,
    string? FailureMessage,
    long? ProcessWorkingSetBeforeBytes = null,
    long? ProcessWorkingSetDeltaBytes = null,
    long? ProcessPrivateMemoryBeforeBytes = null,
    long? ProcessPrivateMemoryDeltaBytes = null);

public sealed record MeasurementSummary(
    int SuccessfulMeasurements,
    double? MedianElapsedMilliseconds,
    double? MedianAbsoluteDeviationMilliseconds,
    double? MinimumElapsedMilliseconds,
    double? MaximumElapsedMilliseconds,
    int RequestedMeasurements,
    int CompletedMeasurements,
    int FailureCount,
    int CancellationCount,
    bool IsComplete)
{
    public static MeasurementSummary From(IEnumerable<BenchmarkMeasurement> measurements, int requestedMeasurements)
    {
        ArgumentNullException.ThrowIfNull(measurements);
        if (requestedMeasurements < 0) throw new ArgumentOutOfRangeException(nameof(requestedMeasurements));
        var records = measurements.ToArray();
        var values = records.Where(m => m.Phase == "measured" && m.Status == MeasurementStatus.Succeeded && m.Output?.ValidationPassed != false && m.ElapsedMilliseconds.HasValue)
            .Select(m => m.ElapsedMilliseconds!.Value).Order().ToArray();
        double? median = null;
        double? dispersion = null;
        double? minimum = null;
        double? maximum = null;
        if (values.Length != 0)
        {
            median = Median(values);
            var deviations = values.Select(value => Math.Abs(value - median.Value)).Order().ToArray();
            dispersion = Median(deviations);
            minimum = values[0];
            maximum = values[^1];
        }
        int completed = records.Count(m => m.Phase == "measured");
        int failures = records.Count(m => m.Status == MeasurementStatus.Failed);
        int cancellations = records.Count(m => m.Status == MeasurementStatus.Cancelled);
        bool complete = completed == requestedMeasurements && failures == 0 && cancellations == 0 && values.Length == requestedMeasurements;
        return new(values.Length, median, dispersion, minimum, maximum, requestedMeasurements, completed, failures, cancellations, complete);
    }

    private static double Median(double[] values)
    {
        int middle = values.Length / 2;
        return (values.Length & 1) == 1 ? values[middle] : values[middle - 1] + (values[middle] - values[middle - 1]) / 2;
    }
}

public sealed record BenchmarkRunResult(
    int SchemaVersion,
    DateTimeOffset TimestampUtc,
    string BuildConfiguration,
    HardwareMetadata Hardware,
    BenchmarkScenario Scenario,
    double? SetupElapsedMilliseconds,
    IReadOnlyList<BenchmarkMeasurement> Measurements,
    MeasurementSummary Summary,
    bool IsSuccessful,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? GpuMetadata = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? StabilityMetadata = null);

public sealed class BenchmarkSession(
    Func<CancellationToken, ValueTask<BenchmarkOutput?>> executeAsync,
    Func<ValueTask>? cleanupAsync = null,
    Func<BenchmarkOutput?, CancellationToken, ValueTask<BenchmarkOutput?>>? validateOutputAsync = null,
    Func<JsonElement?>? gpuMetadata = null) : IAsyncDisposable
{
    public ValueTask<BenchmarkOutput?> ExecuteAsync(CancellationToken cancellationToken) => executeAsync(cancellationToken);

    public JsonElement? GpuMetadata => gpuMetadata?.Invoke();

    public ValueTask<BenchmarkOutput?> ValidateOutputAsync(BenchmarkOutput? output, CancellationToken cancellationToken) =>
        validateOutputAsync?.Invoke(output, cancellationToken) ?? ValueTask.FromResult(output is null ? null : output with { ValidationPassed = true });

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => cleanupAsync?.Invoke() ?? ValueTask.CompletedTask;
}

public sealed record BenchmarkRunPlan(
    BenchmarkScenario Scenario,
    Func<CancellationToken, ValueTask<BenchmarkSession>> SetupAsync,
    int SchemaVersion = 2);

internal sealed record MemorySnapshot(long ManagedHeapBytes, long? WorkingSetBytes, long? PrivateBytes, long? PeakWorkingSetBytes,
    int Gen0Collections, int Gen1Collections, int Gen2Collections)
{
    public static MemorySnapshot Capture()
    {
        long managed = GC.GetTotalMemory(forceFullCollection: false);
        int gen0 = GC.CollectionCount(0);
        int gen1 = GC.CollectionCount(1);
        int gen2 = GC.CollectionCount(2);
        try
        {
            using var process = Process.GetCurrentProcess();
            process.Refresh();
            return new(managed, process.WorkingSet64, process.PrivateMemorySize64, process.PeakWorkingSet64, gen0, gen1, gen2);
        }
        catch (InvalidOperationException)
        {
            return new(managed, null, null, null, gen0, gen1, gen2);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return new(managed, null, null, null, gen0, gen1, gen2);
        }
    }
}
