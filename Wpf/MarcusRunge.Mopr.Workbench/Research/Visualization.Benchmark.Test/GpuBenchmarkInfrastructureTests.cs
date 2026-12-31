using System.IO;
using System.Text.Json;
using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark.Test;

public sealed class GpuBenchmarkInfrastructureTests
{
    [Fact]
    public void ScenariosAndResolutionConfigurationAreDeterministicAndValidated()
    {
        Assert.Equal(GpuMeshScenarioCatalog.All.Select(scenario => scenario.ScenarioId), GpuMeshScenarioCatalog.All.Select(scenario => scenario.ScenarioId));
        Assert.Equal(12, GpuMeshScenarioCatalog.All.Count);
        Assert.Contains(GpuMeshScenarioCatalog.All, scenario => scenario.ScenarioId == "gpu.large.complex");
        Assert.Equal("small", GpuMeshComplexity.Classify(100, 100));
        Assert.Equal("medium", GpuMeshComplexity.Classify(50_000, 25_000));
        Assert.Equal("large", GpuMeshComplexity.Classify(500_000, 249_999));
        Assert.Throws<ArgumentOutOfRangeException>(() => GpuMeshComplexity.Classify(-1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GpuBenchmarkOptions("gpu.small.sphere", "stationary", 0, 1080, 0, 1, 1).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new GpuBenchmarkOptions("gpu.small.sphere", "stationary", 7680, 4320, 0, 1, 1).Validate());
        Assert.Throws<ArgumentException>(() => new GpuBenchmarkOptions("gpu.small.sphere", "manual", 1920, 1080, 0, 1, 1).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new GpuBenchmarkOptions("gpu.small.sphere", "stationary", 1920, 1080, double.NaN, 1, 1).Validate());
        Assert.Throws<ArgumentException>(() => GpuMeshScenarioCatalog.Get("gpu.large.complex;run-all"));
    }

    [Fact]
    public void CameraTrajectoriesAreExplicitAndAdapterMismatchIsNotHidden()
    {
        var state = new CameraState(new(0, -10, 2), new(0, 0, 0), new(0, 0, 1), 0.01, 100, 45, 16d / 9);
        Assert.Equal(CameraNavigationCalculator.Orbit(state, 30, 0), CameraNavigationCalculator.Orbit(state, 30, 0));
        Assert.Equal(CameraNavigationCalculator.Zoom(state, 120, 10), CameraNavigationCalculator.Zoom(state, 120, 10));
        Assert.Equal(CameraNavigationCalculator.Pan(state, 30, 15, 1920, 1080), CameraNavigationCalculator.Pan(state, 30, 15, 1920, 1080));
        Assert.Null(GpuAdapterMatcher.Matches(null, "NVIDIA GeForce RTX 3060 Laptop GPU"));
        Assert.True(GpuAdapterMatcher.Matches("nvidia geforce rtx 3060 laptop gpu", "NVIDIA GeForce RTX 3060 Laptop GPU"));
        Assert.False(GpuAdapterMatcher.Matches("NVIDIA GeForce RTX 3060 Laptop GPU", "Intel(R) UHD Graphics"));
    }

    [Fact]
    public void FrameStatisticsPreserveRawSamplesAndUseNearestRankPercentiles()
    {
        double[] raw = [1, 2, 4, 8];
        var stats = GpuFrameStatistics.FromSamples(raw, 2000, 5, observedFrameCount: 5);
        Assert.Equal(5, stats.FrameCount);
        Assert.Equal(2.5, stats.AverageFramesPerSecond);
        Assert.Equal(3, stats.MedianFrameTimeMilliseconds);
        Assert.Equal(8, stats.P95FrameTimeMilliseconds);
        Assert.Equal(8, stats.P99FrameTimeMilliseconds);
        Assert.Equal(1, stats.MinimumFrameTimeMilliseconds);
        Assert.Equal(8, stats.MaximumFrameTimeMilliseconds);
        Assert.Equal(1, stats.LongFrameCount);
        Assert.Equal("nearest-rank", stats.PercentileMethod);
        Assert.Equal(raw, stats.FrameTimesMilliseconds);
        Assert.True(stats.FrameTimeVarianceMillisecondsSquared > 0);
    }

    [Fact]
    public void EmptyAndInvalidFrameSamplesAreRepresentedExplicitly()
    {
        var empty = GpuFrameStatistics.FromSamples([], 1000);
        Assert.Equal(0, empty.FrameCount);
        Assert.Equal(0, empty.AverageFramesPerSecond);
        Assert.Null(empty.MedianFrameTimeMilliseconds);
        Assert.Null(empty.P95FrameTimeMilliseconds);
        Assert.Empty(empty.FrameTimesMilliseconds);
        Assert.Throws<ArgumentException>(() => GpuFrameStatistics.FromSamples([1, 0], 1000));
        Assert.Throws<ArgumentException>(() => GpuFrameStatistics.FromSamples([1, double.NaN], 1000));
        Assert.Throws<ArgumentOutOfRangeException>(() => GpuFrameStatistics.FromSamples([], 0));
    }

    [Fact]
    public async Task RunnerPreservesGpuMetadataAndReportsCleanupAndIncompleteRuns()
    {
        using var tokenSource = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var scenario = CreateScenario(2);
        bool cleaned = false;
        using var metadataDocument = JsonDocument.Parse("{\"renderer\":\"HelixToolkit.Wpf.SharpDX 3.1.2\"}");
        int executionCount = 0;
        var session = new BenchmarkSession(_ =>
        {
            executionCount++;
            if (executionCount == 2) throw new InvalidOperationException("simulated second-repetition failure");
            return ValueTask.FromResult<BenchmarkOutput?>(new(Width: 320, Height: 240));
        }, () =>
        {
            cleaned = true;
            return ValueTask.CompletedTask;
        }, gpuMetadata: () => metadataDocument.RootElement.Clone());
        var result = await new BenchmarkRunner().RunAsync(new(scenario, _ => ValueTask.FromResult(session), 3), tokenSource.Token);
        Assert.True(cleaned);
        Assert.False(result.Summary.IsComplete);
        Assert.False(result.IsSuccessful);
        Assert.Equal(2, result.Summary.CompletedMeasurements);
        Assert.Equal(1, result.Summary.FailureCount);
        Assert.Equal("HelixToolkit.Wpf.SharpDX 3.1.2", result.GpuMetadata!.Value.GetProperty("renderer").GetString());

        var cleanupFailure = await new BenchmarkRunner().RunAsync(new(CreateScenario(1), _ =>
            ValueTask.FromResult(new BenchmarkSession(_ => ValueTask.FromResult<BenchmarkOutput?>(new(Width: 320, Height: 240)),
                () => ValueTask.FromException(new IOException("device disposal failed")))), 3), TestContext.Current.CancellationToken);
        Assert.False(cleanupFailure.IsSuccessful);
        Assert.Equal(1, cleanupFailure.Summary.FailureCount);
        Assert.Equal(1, cleanupFailure.Summary.SuccessfulMeasurements);
    }

    [Fact]
    public async Task CancellationDuringRenderingMarksRunIncompleteAndCleansUp()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool cleaned = false;
        var session = new BenchmarkSession(async token =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new BenchmarkOutput(320, 240);
        }, () =>
        {
            cleaned = true;
            return ValueTask.CompletedTask;
        });
        Task<BenchmarkRunResult> run = new BenchmarkRunner().RunAsync(new(CreateScenario(1), _ => ValueTask.FromResult(session)), cancellation.Token);
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var result = await run.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(cleaned);
        Assert.False(result.IsSuccessful);
        Assert.Equal(1, result.Summary.CancellationCount);
        Assert.False(result.Summary.IsComplete);
    }

    [Fact]
    public async Task SchemaThreeRoundTripsGpuTelemetryWhileSchemasOneAndTwoRemainReadable()
    {
        using var jsonDetails = JsonDocument.Parse("{\"frameCount\":3,\"frameTimesMilliseconds\":[16.2,17.1]}");
        using var metadata = JsonDocument.Parse("{\"activeAdapterVerified\":true}");
        var scenario = CreateScenario(1);
        var run = await new BenchmarkRunner().RunAsync(new(scenario, _ => ValueTask.FromResult(new BenchmarkSession(
            _ => ValueTask.FromResult<BenchmarkOutput?>(new(320, 240, 12, 8, 1024, ContentFingerprint: "aabb", GpuDetails: jsonDetails.RootElement.Clone())),
            gpuMetadata: () => metadata.RootElement.Clone())), 3), TestContext.Current.CancellationToken);
        string path = Path.Combine(Path.GetTempPath(), $"mopr-gpu-result-{Guid.NewGuid():N}.json");
        try
        {
            await BenchmarkJson.WriteAsync(path, run, TestContext.Current.CancellationToken);
            var read = await BenchmarkJson.ReadAsync(path, TestContext.Current.CancellationToken);
            Assert.Equal(3, read.SchemaVersion);
            Assert.True(read.IsSuccessful);
            Assert.Equal(3, read.Measurements[0].Output!.GpuDetails!.Value.GetProperty("frameCount").GetInt32());
            Assert.True(read.GpuMetadata!.Value.GetProperty("activeAdapterVerified").GetBoolean());
            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
            Assert.Equal(2, document.RootElement.GetProperty("measurements")[0].GetProperty("output").GetProperty("gpuDetails").GetProperty("frameTimesMilliseconds").GetArrayLength());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UnavailableGpuTelemetryRemainsNullRatherThanBeingReportedAsZero()
    {
        var unavailable = new GpuTelemetrySample("active-rendering", DateTimeOffset.UtcNow, "nvidia-smi", "system-wide-per-adapter",
            null, null, null, null, null, null, null, "nvidia-smi unavailable");
        Assert.Null(unavailable.GpuUtilizationPercent);
        Assert.Null(unavailable.GpuMemoryUsedBytes);
        Assert.Null(unavailable.GpuMemoryTotalBytes);
        Assert.Null(unavailable.ProcessGpuMemoryBytes);
        Assert.NotNull(unavailable.UnavailableReason);
    }

    private static BenchmarkScenario CreateScenario(int measuredIterations) => new(
        "gpu.test.small.sphere", BenchmarkWorkloadKind.Mc33Extraction, "gpu/sphere", 8, 8, 8,
        new(1, 1, 1), new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(0, 0, 1),
        "test-only", IsoValue: 0, WarmupIterations: 0, MeasuredIterations: measuredIterations);
}
