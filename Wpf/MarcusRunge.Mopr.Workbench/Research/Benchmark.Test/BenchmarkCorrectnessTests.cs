using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark.Test;

public sealed class BenchmarkCorrectnessTests
{
    [Fact]
    public void BenchmarkEnumsUseLocalizedDescriptionsAndStableNames()
    {
        var workloadConverter = TypeDescriptor.GetConverter(typeof(BenchmarkWorkloadKind));
        var statusConverter = TypeDescriptor.GetConverter(typeof(MeasurementStatus));
        var english = CultureInfo.GetCultureInfo("en-US");
        var german = CultureInfo.GetCultureInfo("de-DE");
        Assert.Equal("DICOM volume reconstruction", workloadConverter.ConvertToString(null, english, BenchmarkWorkloadKind.DicomReconstruction));
        Assert.Equal("Succeeded", statusConverter.ConvertToString(null, english, MeasurementStatus.Succeeded));
        Assert.Equal("DICOM-Volumenrekonstruktion", workloadConverter.ConvertToString(null, german, BenchmarkWorkloadKind.DicomReconstruction));
        Assert.Equal("Erfolgreich", statusConverter.ConvertToString(null, german, MeasurementStatus.Succeeded));
    }

    [Fact]
    public async Task CpuWorkloadsProduceRepeatedlyEquivalentVerifiedOutputs()
    {
        var token = TestContext.Current.CancellationToken;
        var catalog = BenchmarkScenarioCatalog.Create();
        var dicom = catalog.First(item => item.Workload == BenchmarkWorkloadKind.DicomReconstruction)
            with { Width = 8, Height = 8, Depth = 8, WarmupIterations = 1, MeasuredIterations = 3 };
        var mprScenarios = catalog.Where(item => item.Workload == BenchmarkWorkloadKind.MprReconstruction && item.Dataset.StartsWith("small-isotropic/", StringComparison.Ordinal))
            .Select(item => item with { Width = 8, Height = 8, Depth = 8, OutputWidth = 16, OutputHeight = 16, WarmupIterations = 0, MeasuredIterations = 3 });
        var mc33Scenarios = catalog.Where(item => item.Workload == BenchmarkWorkloadKind.Mc33Extraction && item.Dataset.StartsWith("small-isotropic/", StringComparison.Ordinal))
            .Select(item =>
            {
                int size = item.Dataset.Contains("complex", StringComparison.Ordinal) ? 32 : 12;
                return item with { Width = size, Height = size, Depth = size, WarmupIterations = 0, MeasuredIterations = 3 };
            });

        foreach (var scenario in new[] { dicom }.Concat(mprScenarios).Concat(mc33Scenarios))
        {
            var result = await new BenchmarkRunner().RunAsync(
                new(scenario, cancellationToken => BenchmarkWorkloads.SetupAsync(scenario, cancellationToken)), token);
            Assert.True(result.IsSuccessful, $"{scenario.ScenarioId}: {string.Join("; ", result.Measurements.Select(item => item.FailureMessage).Where(message => message is not null))}");
            Assert.Equal(3, result.Summary.SuccessfulMeasurements);
            Assert.All(result.Measurements, measurement => Assert.True(measurement.Output?.ValidationPassed));
            Assert.Single(result.Measurements.Select(item => item.Output!.ContentFingerprint).Distinct(StringComparer.Ordinal));
            Assert.All(result.Measurements, measurement => Assert.Equal("sha256-little-endian-v1", measurement.Output!.FingerprintAlgorithm));
            if (scenario.Workload == BenchmarkWorkloadKind.DicomReconstruction)
            {
                Assert.Equal(scenario.VoxelCount, result.Measurements[0].Output!.VoxelCount);
                Assert.Equal(new[] { -1024d, -920d, -842d }, result.Measurements[0].Output!.SelectedSamples);
            }
            if (scenario.Workload == BenchmarkWorkloadKind.MprReconstruction)
            {
                Assert.Equal(256, result.Measurements[0].Output!.PixelCount);
                Assert.True(result.Measurements[0].Output!.SelectedSamples![1] >= 50);
            }
            if (scenario.Workload == BenchmarkWorkloadKind.Mc33Extraction)
            {
                Assert.True(result.Measurements[0].Output!.VertexCount > 0);
                Assert.True(result.Measurements[0].Output!.TriangleCount > 0);
                Assert.True(result.Measurements[0].Output!.EstimatedMeshBytes > 0);
            }
        }
    }

    [Fact]
    public void FingerprintsAreContentBasedAndStable()
    {
        var geometry = new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity);
        var first = new ScalarVolume(3, 3, 3, geometry);
        var second = new ScalarVolume(3, 3, 3, geometry);
        first[1, 1, 1] = second[1, 1, 1] = 42;
        string expected = DeterministicFingerprints.ForVolume(first);
        Assert.Equal(expected, DeterministicFingerprints.ForVolume(second));
        second[1, 1, 1]++;
        Assert.NotEqual(expected, DeterministicFingerprints.ForVolume(second));
    }

    [Fact]
    public async Task ResourceLimitRejectionsAreFailedMeasurements()
    {
        var baseDicom = BenchmarkScenarioCatalog.Create().First(item => item.Workload == BenchmarkWorkloadKind.DicomReconstruction);
        var cases = new[]
        {
            (Scenario: baseDicom with { Width = 8, Height = 8, Depth = 8, MaximumVoxelBytes = 1, WarmupIterations = 0, MeasuredIterations = 1 }, Failure: typeof(ArgumentOutOfRangeException)),
            (Scenario: BenchmarkScenarioCatalog.Create().First(item => item.Workload == BenchmarkWorkloadKind.MprReconstruction) with { Width = 8, Height = 8, Depth = 8, OutputWidth = 8192, OutputHeight = 8192, WarmupIterations = 0, MeasuredIterations = 1 }, Failure: typeof(ArgumentOutOfRangeException)),
            (Scenario: BenchmarkScenarioCatalog.Create().First(item => item.Workload == BenchmarkWorkloadKind.Mc33Extraction && item.Dataset.Contains("sphere", StringComparison.Ordinal)) with { Width = 12, Height = 12, Depth = 12, MaximumVertices = 0, WarmupIterations = 0, MeasuredIterations = 1 }, Failure: typeof(MeshBudgetExceededException)),
            (Scenario: BenchmarkScenarioCatalog.Create().First(item => item.Workload == BenchmarkWorkloadKind.Mc33Extraction && item.Dataset.Contains("sphere", StringComparison.Ordinal)) with { Width = 12, Height = 12, Depth = 12, MaximumTriangles = 0, WarmupIterations = 0, MeasuredIterations = 1 }, Failure: typeof(MeshBudgetExceededException))
        };

        foreach (var item in cases)
        {
            var result = await new BenchmarkRunner().RunAsync(
                new(item.Scenario, token => BenchmarkWorkloads.SetupAsync(item.Scenario, token)), TestContext.Current.CancellationToken);
            var measurement = Assert.Single(result.Measurements);
            Assert.Equal(MeasurementStatus.Failed, measurement.Status);
            Assert.Equal(item.Failure.FullName, measurement.FailureType);
            Assert.False(result.IsSuccessful);
            Assert.False(result.Summary.IsComplete);
            Assert.Equal(0, result.Summary.SuccessfulMeasurements);
            Assert.Equal(1, result.Summary.FailureCount);
        }
    }

    [Fact]
    public async Task RunnerReportsCleanupAndIterationFailuresAndDoesNotHidePartialRuns()
    {
        var scenario = BenchmarkScenarioCatalog.Create()[0] with { WarmupIterations = 0, MeasuredIterations = 3 };
        int calls = 0;
        var failedIteration = await new BenchmarkRunner().RunAsync(new(scenario, _ => ValueTask.FromResult(new BenchmarkSession(_ =>
        {
            calls++;
            if (calls == 2) throw new InvalidOperationException("iteration failed");
            return ValueTask.FromResult<BenchmarkOutput?>(new(1, 1));
        }))), TestContext.Current.CancellationToken);
        Assert.False(failedIteration.IsSuccessful);
        Assert.Equal(1, failedIteration.Summary.SuccessfulMeasurements);
        Assert.Equal(1, failedIteration.Summary.FailureCount);
        Assert.Equal(2, failedIteration.Summary.CompletedMeasurements);
        Assert.False(failedIteration.Summary.IsComplete);

        var cleanupFailure = await new BenchmarkRunner().RunAsync(new(scenario with { MeasuredIterations = 1 }, _ =>
            ValueTask.FromResult(new BenchmarkSession(_ => ValueTask.FromResult<BenchmarkOutput?>(new(1, 1)),
                () => ValueTask.FromException(new IOException("cleanup failed"))))), TestContext.Current.CancellationToken);
        Assert.False(cleanupFailure.IsSuccessful);
        Assert.Equal(1, cleanupFailure.Summary.SuccessfulMeasurements);
        Assert.Equal(1, cleanupFailure.Summary.FailureCount);
        Assert.Equal("cleanup", Assert.Single(cleanupFailure.Measurements, item => item.Phase == "cleanup").Phase);

        var warmupFailure = await new BenchmarkRunner().RunAsync(new(scenario with { WarmupIterations = 1 }, _ =>
            ValueTask.FromResult(new BenchmarkSession(_ => ValueTask.FromException<BenchmarkOutput?>(new InvalidOperationException("warm-up failed")),
                () => ValueTask.FromException(new IOException("cleanup failed"))))), TestContext.Current.CancellationToken);
        Assert.False(warmupFailure.IsSuccessful);
        Assert.Equal(2, warmupFailure.Summary.FailureCount);
        Assert.Contains(warmupFailure.Measurements, item => item.Phase == "warmup");
        Assert.Contains(warmupFailure.Measurements, item => item.Phase == "cleanup");
    }

    [Fact]
    public async Task CancellationIsReportedAndSubsequentRunSucceeds()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var scenario = BenchmarkScenarioCatalog.Create()[0] with { WarmupIterations = 0, MeasuredIterations = 2 };
        var cancelled = await new BenchmarkRunner().RunAsync(new(scenario, _ => ValueTask.FromResult(new BenchmarkSession(_ =>
        {
            source.Cancel();
            source.Token.ThrowIfCancellationRequested();
            return ValueTask.FromResult<BenchmarkOutput?>(null);
        }))), source.Token);
        Assert.Equal(1, cancelled.Summary.CancellationCount);
        Assert.False(cancelled.IsSuccessful);

        using var alreadyCancelled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        alreadyCancelled.Cancel();
        var beforeExecution = await new BenchmarkRunner().RunAsync(new(scenario, _ => throw new InvalidOperationException("setup must not run")), alreadyCancelled.Token);
        Assert.Equal(MeasurementStatus.Cancelled, Assert.Single(beforeExecution.Measurements).Status);

        var successful = await new BenchmarkRunner().RunAsync(new(scenario with { MeasuredIterations = 1 }, _ =>
            ValueTask.FromResult(new BenchmarkSession(_ => ValueTask.FromResult<BenchmarkOutput?>(new(1, 1))))), TestContext.Current.CancellationToken);
        Assert.True(successful.IsSuccessful);
    }

    [Fact]
    public async Task JsonRoundTripsVersionTwoAndNormalizesVersionOne()
    {
        var scenario = BenchmarkScenarioCatalog.Create()[0] with { WarmupIterations = 0, MeasuredIterations = 1 };
        var result = await new BenchmarkRunner().RunAsync(new(scenario, _ => ValueTask.FromResult(new BenchmarkSession(
            _ => ValueTask.FromResult<BenchmarkOutput?>(new(12, 8))))), TestContext.Current.CancellationToken);
        string v2Path = Path.Combine(Path.GetTempPath(), $"mopr-benchmark-v2-{Guid.NewGuid():N}.json");
        string v1Path = Path.Combine(Path.GetTempPath(), $"mopr-benchmark-v1-{Guid.NewGuid():N}.json");
        try
        {
            await BenchmarkJson.WriteAsync(v2Path, result, TestContext.Current.CancellationToken);
            var v2 = await BenchmarkJson.ReadAsync(v2Path, TestContext.Current.CancellationToken);
            Assert.Equal(2, v2.SchemaVersion);
            Assert.True(v2.IsSuccessful);
            Assert.Equal("succeeded", JsonDocument.Parse(await File.ReadAllTextAsync(v2Path, TestContext.Current.CancellationToken))
                .RootElement.GetProperty("measurements")[0].GetProperty("status").GetString());

            var v1Json = JsonNode.Parse(await File.ReadAllTextAsync(v2Path, TestContext.Current.CancellationToken))!.AsObject();
            v1Json["schemaVersion"] = 1;
            v1Json.Remove("isSuccessful");
            foreach (string field in new[] { "plane", "planePixelSpacingX", "planePixelSpacingY", "maximumVertices", "maximumTriangles" })
                v1Json["scenario"]!.AsObject().Remove(field);
            foreach (string field in new[] { "requestedMeasurements", "completedMeasurements", "failureCount", "cancellationCount", "isComplete" })
                v1Json["summary"]!.AsObject().Remove(field);
            foreach (var measurement in v1Json["measurements"]!.AsArray())
            {
                foreach (string field in new[] { "processWorkingSetBeforeBytes", "processWorkingSetDeltaBytes", "processPrivateMemoryBeforeBytes", "processPrivateMemoryDeltaBytes" })
                    measurement!.AsObject().Remove(field);
                foreach (string field in new[] { "voxelCount", "pixelCount", "fingerprintAlgorithm", "contentFingerprint", "selectedSamples", "validationPassed", "validationMessage" })
                    measurement!["output"]!.AsObject().Remove(field);
            }
            await File.WriteAllTextAsync(v1Path, v1Json.ToJsonString(), TestContext.Current.CancellationToken);
            var v1 = await BenchmarkJson.ReadAsync(v1Path, TestContext.Current.CancellationToken);
            Assert.Equal(1, v1.SchemaVersion);
            Assert.True(v1.IsSuccessful);
            Assert.Equal(1, v1.Summary.RequestedMeasurements);
            await Assert.ThrowsAsync<FileNotFoundException>(() => BenchmarkJson.ReadAsync(Path.Combine(Path.GetTempPath(), $"missing-mopr-result-{Guid.NewGuid():N}.json"), TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(v2Path);
            File.Delete(v1Path);
        }
    }
}
