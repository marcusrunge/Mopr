using System.Diagnostics;
using System.Text.Json;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public sealed class BenchmarkRunner
{
    private static readonly SemaphoreSlim ProcessMeasurementGate = new(1, 1);
    private readonly HardwareMetadata hardware;

    public BenchmarkRunner(HardwareMetadataOverrides? hardwareOverrides = null) => hardware = HardwareMetadata.Collect(hardwareOverrides);

    public async Task<BenchmarkRunResult> RunAsync(BenchmarkRunPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(plan.Scenario);
        ArgumentNullException.ThrowIfNull(plan.SetupAsync);
        if (plan.SchemaVersion is not (2 or 3)) throw new ArgumentOutOfRangeException(nameof(plan.SchemaVersion));
        plan.Scenario.Validate();
        DateTimeOffset timestampUtc = DateTimeOffset.UtcNow;
        try
        {
            await ProcessMeasurementGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            return BuildResult(plan.Scenario, timestampUtc, null, [Failure("queue", null, exception)], plan.SchemaVersion);
        }

        try
        {
            var measurements = new List<BenchmarkMeasurement>();
            BenchmarkSession? session = null;
            double? setupMilliseconds = null;
            var setupTimer = Stopwatch.StartNew();
            try
            {
                session = await plan.SetupAsync(cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("Benchmark setup returned no session.");
                setupTimer.Stop();
                setupMilliseconds = setupTimer.Elapsed.TotalMilliseconds;
            }
            catch (Exception exception)
            {
                setupTimer.Stop();
                setupMilliseconds = setupTimer.Elapsed.TotalMilliseconds;
                measurements.Add(Failure("setup", null, exception));
                return BuildResult(plan.Scenario, timestampUtc, setupMilliseconds, measurements, plan.SchemaVersion);
            }

            JsonElement? gpuMetadata = null;
            try
            {
                bool warmupFailed = false;
                for (int warmup = 0; warmup < plan.Scenario.WarmupIterations; warmup++)
                {
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        _ = await session.ExecuteAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception exception)
                    {
                        measurements.Add(Failure("warmup", warmup + 1, exception));
                        warmupFailed = true;
                        break;
                    }
                }

                for (int iteration = 1; !warmupFailed && iteration <= plan.Scenario.MeasuredIterations; iteration++)
                {
                    var before = MemorySnapshot.Capture();
                    var timer = Stopwatch.StartNew();
                    BenchmarkOutput? output = null;
                    Exception? failure = null;
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        output = await session.ExecuteAsync(cancellationToken).ConfigureAwait(false)
                            ?? throw new InvalidOperationException("Benchmark operation returned no output.");
                    }
                    catch (Exception exception)
                    {
                        failure = exception;
                    }
                    timer.Stop();
                    var after = MemorySnapshot.Capture();
                    if (failure is null)
                    {
                        try
                        {
                            output = await session.ValidateOutputAsync(output, cancellationToken).ConfigureAwait(false)
                                ?? throw new InvalidOperationException("Benchmark output validation returned no result.");
                            if (output.ValidationPassed == false)
                                failure = new InvalidDataException(output.ValidationMessage ?? "Benchmark output validation failed.");
                        }
                        catch (Exception exception)
                        {
                            failure = exception;
                        }
                    }
                    measurements.Add(Measure(iteration, timer.Elapsed.TotalMilliseconds, before, after, output, failure));
                    if (failure is not null) break;
                }
            }
            finally
            {
                try
                {
                    await session.DisposeAsync().ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    measurements.Add(Failure("cleanup", null, exception));
                }
            }
            try
            {
                gpuMetadata = session.GpuMetadata;
            }
            catch (Exception exception)
            {
                measurements.Add(Failure("result-collection", null, exception));
            }

            return BuildResult(plan.Scenario, timestampUtc, setupMilliseconds, measurements, plan.SchemaVersion, gpuMetadata);
        }
        finally
        {
            ProcessMeasurementGate.Release();
        }
    }

    private BenchmarkRunResult BuildResult(BenchmarkScenario scenario, DateTimeOffset timestampUtc, double? setupMilliseconds, List<BenchmarkMeasurement> measurements, int schemaVersion, JsonElement? gpuMetadata = null)
    {
        var snapshot = measurements.ToArray();
        var summary = MeasurementSummary.From(snapshot, scenario.MeasuredIterations);
        return new(schemaVersion, timestampUtc, hardware.BuildConfiguration, hardware, scenario, setupMilliseconds, snapshot, summary, summary.IsComplete, gpuMetadata);
    }

    private static BenchmarkMeasurement Measure(int iteration, double elapsedMilliseconds, MemorySnapshot before, MemorySnapshot after, BenchmarkOutput? output, Exception? failure)
    {
        var status = failure switch
        {
            OperationCanceledException => MeasurementStatus.Cancelled,
            null => MeasurementStatus.Succeeded,
            _ => MeasurementStatus.Failed
        };
        return new("measured", iteration, status, elapsedMilliseconds,
            before.ManagedHeapBytes, after.ManagedHeapBytes, after.ManagedHeapBytes - before.ManagedHeapBytes,
            after.WorkingSetBytes, after.PrivateBytes, after.PeakWorkingSetBytes,
            after.Gen0Collections - before.Gen0Collections, after.Gen1Collections - before.Gen1Collections, after.Gen2Collections - before.Gen2Collections,
            output, failure?.GetType().FullName, failure?.Message,
            before.WorkingSetBytes, Difference(after.WorkingSetBytes, before.WorkingSetBytes),
            before.PrivateBytes, Difference(after.PrivateBytes, before.PrivateBytes));
    }

    private static long? Difference(long? after, long? before) => after.HasValue && before.HasValue ? after.Value - before.Value : null;

    private static BenchmarkMeasurement Failure(string phase, int? iteration, Exception exception)
    {
        var status = exception is OperationCanceledException ? MeasurementStatus.Cancelled : MeasurementStatus.Failed;
        return new(phase, iteration, status, null, null, null, null, null, null, null, null, null, null, null,
            exception.GetType().FullName, exception.Message);
    }
}
