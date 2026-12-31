using System.Text.Json;
using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark.Test;

public sealed class BenchmarkInfrastructureTests
{
    [Fact]
    public void ScenarioCatalogIsStableAndCoversRequiredCpuWorkloads()
    {
        var first = BenchmarkScenarioCatalog.Create();
        var second = BenchmarkScenarioCatalog.Create();
        Assert.Equal(first.Select(item => item.ScenarioId), second.Select(item => item.ScenarioId));
        Assert.Equal(first.Count, first.Select(item => item.ScenarioId).Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(first, scenario => scenario.Workload == BenchmarkWorkloadKind.DicomReconstruction && scenario.Width == 512 && scenario.Height == 512 && scenario.Depth == 500);
        Assert.Contains(first, scenario => scenario.Workload == BenchmarkWorkloadKind.MprReconstruction && scenario.OutputWidth == 1024 && scenario.OutputHeight == 1024 && scenario.Interpolation == "trilinear");
        Assert.Contains(first, scenario => scenario.Workload == BenchmarkWorkloadKind.Mc33Extraction && scenario.Dataset.Contains("complex", StringComparison.Ordinal) && scenario.IsoValue == 40);
        Assert.Contains(first, scenario => scenario.Spacing.X != scenario.Spacing.Y && scenario.Origin != default && scenario.OrientationX != new Vector3D(1, 0, 0));
    }

    [Fact]
    public void InvalidScenarioAndHardwareConfigurationAreRejected()
    {
        var scenario = BenchmarkScenarioCatalog.Create()[0] with { ScenarioId = "bad id" };
        Assert.Throws<ArgumentException>(scenario.Validate);
        Assert.Throws<ArgumentException>(() => new HardwareMetadataOverrides { DisplayResolution = "1920*1080" }.Validate());
        Assert.Throws<ArgumentException>(() => new HardwareMetadataOverrides { InstalledRamBytes = 100, AvailableRamBytes = 101 }.Validate());
        var invalidIterations = BenchmarkScenarioCatalog.Create()[0] with { MeasuredIterations = 0 };
        Assert.Throws<ArgumentOutOfRangeException>(invalidIterations.Validate);
        var invalidMpr = BenchmarkScenarioCatalog.Create().First(item => item.Workload == BenchmarkWorkloadKind.MprReconstruction) with { Interpolation = "cubic" };
        Assert.Throws<ArgumentException>(invalidMpr.Validate);
        var belowDataBudget = BenchmarkScenarioCatalog.Create()[0] with { MaximumVoxelBytes = 1 };
        belowDataBudget.Validate();
    }

    [Fact]
    public async Task RunnerSeparatesSetupAndMeasurementsAndCleansUp()
    {
        int executions = 0;
        int cleanups = 0;
        var scenario = BenchmarkScenarioCatalog.Create()[0] with { WarmupIterations = 1, MeasuredIterations = 3 };
        var plan = new BenchmarkRunPlan(scenario, _ =>
        {
            Thread.Sleep(2);
            return ValueTask.FromResult(new BenchmarkSession(_ =>
            {
                executions++;
                return ValueTask.FromResult<BenchmarkOutput?>(new(3, 4));
            }, () =>
            {
                cleanups++;
                return ValueTask.CompletedTask;
            }));
        });

        var result = await new BenchmarkRunner().RunAsync(plan, TestContext.Current.CancellationToken);

        Assert.True(result.SetupElapsedMilliseconds >= 0);
        Assert.Equal(4, executions);
        Assert.Equal(1, cleanups);
        Assert.Equal(3, result.Measurements.Count);
        Assert.All(result.Measurements, measurement => Assert.Equal(MeasurementStatus.Succeeded, measurement.Status));
        Assert.Equal(3, result.Summary.SuccessfulMeasurements);
    }

    [Fact]
    public async Task RunnerRecordsCancellationAndStillCleansUp()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        int cleanups = 0;
        var scenario = BenchmarkScenarioCatalog.Create()[0] with { WarmupIterations = 0, MeasuredIterations = 3 };
        var plan = new BenchmarkRunPlan(scenario, _ => ValueTask.FromResult(new BenchmarkSession(_ =>
        {
            source.Cancel();
            source.Token.ThrowIfCancellationRequested();
            return ValueTask.FromResult<BenchmarkOutput?>(null);
        }, () =>
        {
            cleanups++;
            return ValueTask.CompletedTask;
        })));

        var result = await new BenchmarkRunner().RunAsync(plan, source.Token);

        Assert.Equal(MeasurementStatus.Cancelled, Assert.Single(result.Measurements).Status);
        Assert.Equal(0, result.Summary.SuccessfulMeasurements);
        Assert.Equal(1, cleanups);
    }

    [Fact]
    public void MedianAndDispersionUseSuccessfulSamplesOnly()
    {
        var samples = new[] { 1d, 3d, 100d }.Select((time, index) => new BenchmarkMeasurement(
            "measured", index + 1, MeasurementStatus.Succeeded, time, null, null, null, null, null, null, null, null, null, null, null, null)).ToList();
        samples.Add(new("measured", 4, MeasurementStatus.Failed, 900, null, null, null, null, null, null, null, null, null, null, "Exception", "failure"));

        var summary = MeasurementSummary.From(samples, 3);

        Assert.Equal(3, summary.SuccessfulMeasurements);
        Assert.Equal(3, summary.MedianElapsedMilliseconds);
        Assert.Equal(2, summary.MedianAbsoluteDeviationMilliseconds);
        Assert.Equal(1, summary.MinimumElapsedMilliseconds);
        Assert.Equal(100, summary.MaximumElapsedMilliseconds);
    }

    [Fact]
    public void HardwareCollectionReportsUnavailableValuesWithoutFabrication()
    {
        var hardware = HardwareMetadata.Collect();
        Assert.False(string.IsNullOrWhiteSpace(hardware.OperatingSystem));
        Assert.False(string.IsNullOrWhiteSpace(hardware.RuntimeVersion));
        Assert.True(hardware.LogicalProcessorCount > 0);
        Assert.Null(hardware.GpuModel);
        Assert.Null(hardware.GpuDriver);
        Assert.Null(hardware.DisplayResolution);
        Assert.Null(hardware.RenderingResolution);
        Assert.Null(hardware.PowerProfile);
        Assert.Contains(hardware.BuildConfiguration, new[] { "Debug", "Release" });

        var supplied = HardwareMetadata.Collect(new HardwareMetadataOverrides { GpuModel = "Test GPU", GpuDriver = "1.2", DisplayResolution = "1920x1080" });
        Assert.Equal("Test GPU", supplied.GpuModel);
        Assert.Equal("1.2", supplied.GpuDriver);
        Assert.Equal("1920x1080", supplied.DisplayResolution);
    }

    [Fact]
    public async Task JsonResultsHaveStableSchemaAndKeepUnavailableFieldsNull()
    {
        var scenario = BenchmarkScenarioCatalog.Create()[0] with { WarmupIterations = 0, MeasuredIterations = 1 };
        var result = await new BenchmarkRunner().RunAsync(new(scenario, _ => ValueTask.FromResult(new BenchmarkSession(
            _ => ValueTask.FromResult<BenchmarkOutput?>(new(12, 8))))), TestContext.Current.CancellationToken);
        string path = Path.Combine(Path.GetTempPath(), $"mopr-benchmark-{Guid.NewGuid():N}.json");
        try
        {
            await BenchmarkJson.WriteAsync(path, result, TestContext.Current.CancellationToken);
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
            Assert.Equal(2, json.RootElement.GetProperty("schemaVersion").GetInt32());
            Assert.Equal("succeeded", json.RootElement.GetProperty("measurements")[0].GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("hardware").GetProperty("gpuModel").ValueKind);
            Assert.Throws<IOException>(() => BenchmarkJson.WriteAsync(path, result, TestContext.Current.CancellationToken).GetAwaiter().GetResult());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SetupFailureIsReportedWithoutMeasuredSamples()
    {
        var scenario = BenchmarkScenarioCatalog.Create()[0];
        var result = await new BenchmarkRunner().RunAsync(new(scenario, _ => throw new InvalidOperationException("setup failed")), TestContext.Current.CancellationToken);
        var measurement = Assert.Single(result.Measurements);
        Assert.Equal("setup", measurement.Phase);
        Assert.Equal(MeasurementStatus.Failed, measurement.Status);
        Assert.Equal("setup failed", measurement.FailureMessage);
        Assert.True(result.SetupElapsedMilliseconds >= 0);
    }
}
