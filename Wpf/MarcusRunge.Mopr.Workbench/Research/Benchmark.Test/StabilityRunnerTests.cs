using System.IO;
using System.Text.Json;
using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark.Test;

public sealed class StabilityRunnerTests
{
    [Fact]
    public void GrowthAnalysisUsesTheilSenMedianAndDoesNotInventUnavailableValues()
    {
        var growth = ResourceGrowthAnalyzer.Analyze([10L, 12L, 14L, 16L]);
        Assert.Equal(10, growth.InitialBytes);
        Assert.Equal(16, growth.FinalBytes);
        Assert.Equal(10, growth.MinimumBytes);
        Assert.Equal(16, growth.MaximumBytes);
        Assert.Equal(13, growth.MedianBytes);
        Assert.Equal(6, growth.AbsoluteGrowthBytes);
        Assert.Equal(60, growth.RelativeGrowthPercent);
        Assert.Equal(2, growth.TheilSenGrowthBytesPerCycle);
        Assert.Equal("growth-observed", growth.Classification);

        var missing = ResourceGrowthAnalyzer.Analyze([null, null]);
        Assert.Equal("measurement-unavailable", missing.Classification);
        Assert.Null(missing.InitialBytes);
        Assert.Null(missing.TheilSenGrowthBytesPerCycle);
        Assert.Equal("inconclusive", ResourceGrowthAnalyzer.Analyze([10L, 10L]).Classification);
        Assert.Equal("stable", ResourceGrowthAnalyzer.Analyze([12L, 10L, 8L]).Classification);
    }

    [Fact]
    public async Task RunnerRecordsCycleMemoryCleanupAndNaturalGcWithoutForcingCollection()
    {
        int executions = 0;
        int cleanups = 0;
        var run = await new StabilityRunner().RunAsync(CreateScenario(), 3, "natural", (_, _) => ValueTask.FromResult(
            new BenchmarkSession(_ =>
            {
                executions++;
                return ValueTask.FromResult<BenchmarkOutput?>(new(Width: 4, Height: 4, VoxelCount: 64, ValidationPassed: true));
            }, () =>
            {
                cleanups++;
                return ValueTask.CompletedTask;
            })), "smoke", TestContext.Current.CancellationToken);

        Assert.True(run.IsSuccessful);
        Assert.Equal(4, run.SchemaVersion);
        Assert.Equal(3, executions);
        Assert.Equal(3, cleanups);
        Assert.Equal(3, run.Measurements.Count);
        Assert.Equal(3, run.Summary.SuccessfulMeasurements);
        var stability = run.StabilityMetadata!.Value;
        Assert.Equal(3, stability.GetProperty("completedCycleCount").GetInt32());
        Assert.Equal("natural", stability.GetProperty("garbageCollectionMode").GetString());
        foreach (var cycle in stability.GetProperty("cycles").EnumerateArray())
        {
            Assert.False(cycle.GetProperty("forcedFullGcRequested").GetBoolean());
            Assert.True(cycle.GetProperty("beforeCycle").GetProperty("managedHeapBytes").GetInt64() > 0);
            Assert.True(cycle.GetProperty("afterExecution").GetProperty("timestampUtc").GetDateTimeOffset() > DateTimeOffset.MinValue);
            Assert.True(cycle.GetProperty("afterCleanup").GetProperty("timestampUtc").GetDateTimeOffset() > DateTimeOffset.MinValue);
        }
    }

    [Fact]
    public async Task StandardProfileSupportsTwentyCyclesAndDetectsNondeterministicOutput()
    {
        int cycle = 0;
        var run = await new StabilityRunner().RunAsync(CreateScenario(), 20, "natural", (_, _) => ValueTask.FromResult(
            new BenchmarkSession(_ =>
            {
                int current = ++cycle;
                return ValueTask.FromResult<BenchmarkOutput?>(new(Width: current == 1 ? 4 : 5, ValidationPassed: true));
            })), "standard", TestContext.Current.CancellationToken);
        Assert.False(run.IsSuccessful);
        Assert.Equal(19, run.Summary.FailureCount);
        Assert.Equal(20, run.StabilityMetadata!.Value.GetProperty("requestedCycleCount").GetInt32());
        Assert.Equal("Stability cycle 2 produced a different result shape or deterministic fingerprint.",
            run.StabilityMetadata.Value.GetProperty("cycles")[1].GetProperty("failureMessage").GetString());
    }

    [Fact]
    public async Task ControlledGcModeIsRecordedAndCleanupFailureFailsCycle()
    {
        var run = await new StabilityRunner().RunAsync(CreateScenario(), 3, "controlled-post-cleanup", (_, _) => ValueTask.FromResult(
            new BenchmarkSession(_ => ValueTask.FromResult<BenchmarkOutput?>(new(ValidationPassed: true)),
                () => ValueTask.FromException(new IOException("owned resource disposal failed")))), "smoke", TestContext.Current.CancellationToken);
        Assert.False(run.IsSuccessful);
        Assert.Equal(3, run.Summary.FailureCount);
        Assert.Equal(3, run.StabilityMetadata!.Value.GetProperty("failedCycleCount").GetInt32());
        Assert.All(run.StabilityMetadata.Value.GetProperty("cycles").EnumerateArray(), cycle =>
        {
            Assert.True(cycle.GetProperty("forcedFullGcRequested").GetBoolean());
            Assert.Equal("failed", cycle.GetProperty("status").GetString());
            Assert.Contains("owned resource disposal failed", cycle.GetProperty("cleanupFailures")[0].GetString());
        });
    }

    [Fact]
    public async Task FailedCycleIsRecordedAndFollowingCyclesRecover()
    {
        int count = 0;
        var run = await new StabilityRunner().RunAsync(CreateScenario(), 3, "natural", (_, _) => ValueTask.FromResult(
            new BenchmarkSession(_ =>
            {
                if (++count == 1) throw new MeshBudgetExceededException("configured mesh budget rejected output");
                return ValueTask.FromResult<BenchmarkOutput?>(new(ValidationPassed: true));
            })), "smoke", TestContext.Current.CancellationToken);
        Assert.False(run.IsSuccessful);
        Assert.Equal(3, count);
        var cycles = run.StabilityMetadata!.Value.GetProperty("cycles").EnumerateArray().ToArray();
        Assert.Equal("resource-budget-rejection", cycles[0].GetProperty("failureCategory").GetString());
        Assert.Equal("succeeded", cycles[1].GetProperty("status").GetString());
        Assert.Equal(2, run.StabilityMetadata.Value.GetProperty("successfulCycleCount").GetInt32());
    }

    [Fact]
    public async Task CancellationIsRecordedAndSessionCleanupStillRuns()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool cleaned = false;
        Task<BenchmarkRunResult> runTask = new StabilityRunner().RunAsync(CreateScenario(), 3, "natural", (_, _) => ValueTask.FromResult(
            new BenchmarkSession(async token =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return new BenchmarkOutput(ValidationPassed: true);
            }, () =>
            {
                cleaned = true;
                return ValueTask.CompletedTask;
            })), "smoke", cancellation.Token);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var run = await runTask.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(run.IsSuccessful);
        Assert.True(cleaned);
        Assert.Equal(1, run.StabilityMetadata!.Value.GetProperty("cancelledCycleCount").GetInt32());
        Assert.Equal("cancelled", run.StabilityMetadata.Value.GetProperty("cycles")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task PreCancellationAndInvalidConfigurationDoNotRunCycles()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        int setupCount = 0;
        var run = await new StabilityRunner().RunAsync(CreateScenario(), 3, "natural", (_, _) =>
        {
            setupCount++;
            return ValueTask.FromResult(new BenchmarkSession(_ => ValueTask.FromResult<BenchmarkOutput?>(new())));
        }, "smoke", cancellation.Token);
        Assert.Equal(0, setupCount);
        Assert.False(run.IsSuccessful);
        Assert.Equal(1, run.StabilityMetadata!.Value.GetProperty("cancelledCycleCount").GetInt32());
        await Assert.ThrowsAsync<ArgumentException>(() => new StabilityRunner().RunAsync(CreateScenario(), 20, "natural",
            (_, _) => ValueTask.FromResult(new BenchmarkSession(_ => ValueTask.FromResult<BenchmarkOutput?>(new()))), "smoke", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() => new StabilityRunner().RunAsync(CreateScenario(), 3, "unknown",
            (_, _) => ValueTask.FromResult(new BenchmarkSession(_ => ValueTask.FromResult<BenchmarkOutput?>(new()))), "smoke", TestContext.Current.CancellationToken));
    }

    [Fact]
    public void WeakReferenceDiagnosticOnlyChecksManagedCollectibility()
    {
        var reference = StabilityRetentionDiagnostics.CreateWeakReference(() => new RetentionProbe());
        Assert.True(StabilityRetentionDiagnostics.IsCollectedAfterForcedDiagnosticGc(reference));
    }

    [Fact]
    public async Task SchemaFourStabilityResultsRoundTripAndLegacySchemasRemainReadable()
    {
        var run = await new StabilityRunner().RunAsync(CreateScenario(), 3, "natural", (_, _) => ValueTask.FromResult(
            new BenchmarkSession(_ => ValueTask.FromResult<BenchmarkOutput?>(new(ValidationPassed: true)))), "smoke", TestContext.Current.CancellationToken);
        string path = Path.Combine(Path.GetTempPath(), $"mopr-stability-{Guid.NewGuid():N}.json");
        try
        {
            await BenchmarkJson.WriteAsync(path, run, TestContext.Current.CancellationToken);
            var read = await BenchmarkJson.ReadAsync(path, TestContext.Current.CancellationToken);
            Assert.Equal(4, read.SchemaVersion);
            Assert.Equal(3, read.StabilityMetadata!.Value.GetProperty("requestedCycleCount").GetInt32());
        }
        finally { File.Delete(path); }
    }

    private static BenchmarkScenario CreateScenario()
    {
        var source = BenchmarkScenarioCatalog.Create().First(item => item.Workload == BenchmarkWorkloadKind.Mc33Extraction && item.Width == 128 && item.IsoValue == 0);
        return source with { ScenarioId = "mopr.f7.stability.test", WarmupIterations = 0, MeasuredIterations = 1 };
    }

    private sealed class RetentionProbe { }
}
