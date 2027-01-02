using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark.Test;

public sealed class HardwareComparisonTests
{
    private static readonly BenchmarkScenario BaseScenario = BenchmarkScenarioCatalog.Create()[0] with
    {
        WarmupIterations = 0,
        MeasuredIterations = 2
    };

    [Fact]
    public void EquivalentCpuResultsCompareMediansAndPermitDifferentHardware()
    {
        var a = CpuRun(BaseScenario, [10, 20], hardwareName: "Computer A");
        var b = CpuRun(BaseScenario, [5, 15], hardwareName: "Computer B");

        var comparison = HardwareComparison.Compare(a, b);

        Assert.Equal("compatible", comparison.CompatibilityStatus);
        Assert.True(comparison.WorkloadEquivalent);
        Assert.Equal(2d / 3d, comparison.Cpu!.RatioBtoA);
        Assert.Equal(15, comparison.Cpu.MedianElapsedMillisecondsA);
        Assert.Equal(10, comparison.Cpu.MedianElapsedMillisecondsB);
        Assert.NotEqual(comparison.MachineA.CpuModel, comparison.MachineB.CpuModel);
    }

    [Fact]
    public void DifferentIterationProtocolsAreReportedWithoutChangingWorkloadEquivalence()
    {
        var a = CpuRun(BaseScenario, [10, 20]);
        var b = CpuRun(BaseScenario with { WarmupIterations = 1, MeasuredIterations = 3 }, [5, 15, 25]);

        var comparison = HardwareComparison.Compare(a, b);

        Assert.True(comparison.WorkloadEquivalent);
        Assert.False(comparison.MeasurementProtocolEquivalent);
        Assert.Equal("insufficient-evidence", comparison.CompatibilityStatus);
        Assert.Null(comparison.Cpu!.RatioBtoA);
        Assert.Contains(comparison.MeasurementLimitations, item => item.Contains("iteration protocol differs", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("scenario identifier")]
    [InlineData("dataset")]
    [InlineData("width")]
    [InlineData("algorithm")]
    public void ScenarioDifferencesAreIncompatible(string difference)
    {
        var changed = difference switch
        {
            "scenario identifier" => BaseScenario with { ScenarioId = "other.scenario" },
            "dataset" => BaseScenario with { Dataset = "other-dataset" },
            "width" => BaseScenario with { Width = BaseScenario.Width + 1 },
            _ => BaseScenario with { Algorithm = "different algorithm" }
        };

        var result = HardwareComparison.Compare(CpuRun(BaseScenario, [10, 20]), CpuRun(changed, [11, 21]));

        Assert.Equal("incompatible", result.CompatibilityStatus);
        Assert.False(result.WorkloadEquivalent);
        Assert.Contains(result.IncompatibilityReasons, item => item.Contains(difference, StringComparison.OrdinalIgnoreCase));
        Assert.Null(result.Cpu!.RatioBtoA);
    }

    [Fact]
    public void DifferentDeterministicFingerprintsAreRejectedAndMissingFingerprintsAreDisclosed()
    {
        var different = HardwareComparison.Compare(CpuRun(BaseScenario, [10, 20]), CpuRun(BaseScenario, [11, 21], fingerprint: "different"));
        var missing = HardwareComparison.Compare(CpuRun(BaseScenario, [10, 20]), CpuRun(BaseScenario, [11, 21], fingerprint: null));

        Assert.Contains(different.IncompatibilityReasons, item => item.Contains("fingerprints", StringComparison.OrdinalIgnoreCase));
        Assert.Null(different.Cpu!.RatioBtoA);
        Assert.Equal("insufficient-evidence", missing.CompatibilityStatus);
        Assert.Null(missing.Cpu!.RatioBtoA);
        Assert.Contains(missing.MeasurementLimitations, item => item.Contains("fingerprint", StringComparison.OrdinalIgnoreCase));

        var missingOutputRun = CpuRun(BaseScenario, [10, 20]) with
        {
            Measurements = [CpuRun(BaseScenario, [10, 20]).Measurements[0],
                CpuRun(BaseScenario, [10, 20]).Measurements[1] with { Output = null }]
        };
        var missingOutput = HardwareComparison.Compare(missingOutputRun, CpuRun(BaseScenario, [5, 15]));
        Assert.Equal("insufficient-evidence", missingOutput.CompatibilityStatus);
        Assert.Null(missingOutput.Cpu!.RatioBtoA);
        Assert.Contains(missingOutput.MeasurementLimitations, item => item.Contains("no output record", StringComparison.Ordinal));
    }

    [Fact]
    public void CpuRatioOverflowIsReportedAsInsufficientEvidence()
    {
        var scenario = BaseScenario with { MeasuredIterations = 2 };
        var comparison = HardwareComparison.Compare(CpuRun(scenario, [double.Epsilon, double.Epsilon]),
            CpuRun(scenario, [double.MaxValue, double.MaxValue]));

        Assert.Equal("insufficient-evidence", comparison.CompatibilityStatus);
        Assert.Null(comparison.Cpu!.RatioBtoA);
        Assert.Contains(comparison.MeasurementLimitations, item => item.Contains("ratio is non-finite", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(MeasurementStatus.Failed)]
    [InlineData(MeasurementStatus.Cancelled)]
    public void FailedAndCancelledRunsAreRejected(MeasurementStatus status)
    {
        var result = CpuRun(BaseScenario, [10, 20]) with
        {
            IsSuccessful = false,
            Measurements = [Measurement(status, 10, "same")],
            Summary = new(0, null, null, null, null, 2, 1, status == MeasurementStatus.Failed ? 1 : 0,
                status == MeasurementStatus.Cancelled ? 1 : 0, false)
        };

        var comparison = HardwareComparison.Compare(result, CpuRun(BaseScenario, [10, 20]));

        Assert.Equal("incompatible", comparison.CompatibilityStatus);
        Assert.Contains(comparison.IncompatibilityReasons, item => item.Contains(status == MeasurementStatus.Failed ? "failed" : "cancelled", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MissingMeasurementsAndIncompleteRunsAreRejected()
    {
        var complete = CpuRun(BaseScenario, [10, 20]);
        var missing = complete with { IsSuccessful = false, Measurements = [], Summary = new(0, null, null, null, null, 2, 0, 0, 0, false) };
        var incomplete = CpuRun(BaseScenario, [10]) with { IsSuccessful = false };

        Assert.Contains(HardwareComparison.Compare(missing, complete).IncompatibilityReasons, item => item.Contains("no valid successful", StringComparison.Ordinal));
        Assert.Contains(HardwareComparison.Compare(incomplete, complete).IncompatibilityReasons, item => item.Contains("incomplete", StringComparison.Ordinal));
    }

    [Fact]
    public void ZeroDenominatorAndNonFiniteValuesDoNotProduceRatios()
    {
        var zero = CpuRun(BaseScenario with { MeasuredIterations = 1 }, [0]);
        var normal = CpuRun(BaseScenario with { MeasuredIterations = 1 }, [10]);
        var nonFinite = CpuRun(BaseScenario with { MeasuredIterations = 1 }, [double.NaN]);

        var zeroComparison = HardwareComparison.Compare(zero, normal);
        var nonFiniteComparison = HardwareComparison.Compare(nonFinite, normal);

        Assert.Null(zeroComparison.Cpu!.RatioBtoA);
        Assert.Contains(zeroComparison.MeasurementLimitations, item => item.Contains("median is zero", StringComparison.Ordinal));
        Assert.Equal("incompatible", nonFiniteComparison.CompatibilityStatus);
        Assert.Null(nonFiniteComparison.Cpu!.RatioBtoA);
    }

    [Fact]
    public void GpuComparisonAllowsDifferentVerifiedAdaptersAndExtractsCallbacks()
    {
        var a = GpuRun("Adapter A", verified: true, callbackInterval: 10, camera: "rotation");
        var b = GpuRun("Adapter B", verified: true, callbackInterval: 20, camera: "rotation");

        var comparison = HardwareComparison.Compare(a, b);

        Assert.Equal("insufficient-evidence", comparison.CompatibilityStatus);
        Assert.False(comparison.MeasurementProtocolEquivalent);
        Assert.Equal("Adapter A", comparison.GpuCallbacks!.AdapterA.AdapterName);
        Assert.Equal("Adapter B", comparison.GpuCallbacks.AdapterB.AdapterName);
        Assert.Equal(4, comparison.GpuCallbacks.FrameCallbackCountA);
        Assert.Equal(10, comparison.GpuCallbacks.MedianCallbackIntervalMillisecondsA);
        Assert.Equal(95d, comparison.GpuCallbacks.P95CallbackIntervalMillisecondsA);
        Assert.Equal(4d, comparison.GpuCallbacks.CallbackFrequencyPerSecondA);
        Assert.Contains(comparison.MeasurementLimitations, item => item.Contains("not GPU execution", StringComparison.Ordinal));
        Assert.Contains(comparison.MeasurementLimitations, item => item.Contains("not percentiles pooled", StringComparison.Ordinal));
        Assert.Contains(comparison.MeasurementLimitations, item => item.Contains("system-wide", StringComparison.Ordinal));
        Assert.Contains(comparison.MeasurementLimitations, item => item.Contains("requested warm-up duration", StringComparison.Ordinal));
    }

    [Fact]
    public void GpuAdapterVerificationResolutionAndCameraAreValidated()
    {
        var unverified = HardwareComparison.Compare(GpuRun("GPU", verified: false), GpuRun("GPU 2", verified: true));
        var preferredMismatch = HardwareComparison.Compare(GpuRun("GPU", verified: true, preferredAdapter: "Expected GPU", preferredAdapterMatched: false), GpuRun("GPU 2", verified: true));
        var resolution = HardwareComparison.Compare(GpuRun("GPU", verified: true), GpuRun("GPU 2", verified: true, width: 1280));
        var camera = HardwareComparison.Compare(GpuRun("GPU", verified: true, camera: "stationary"), GpuRun("GPU 2", verified: true, camera: "pan"));
        var trajectory = HardwareComparison.Compare(GpuRun("GPU", verified: true, camera: "rotation", trajectory: "trajectory-a"),
            GpuRun("GPU 2", verified: true, camera: "rotation", trajectory: "trajectory-b"));

        Assert.Contains(unverified.IncompatibilityReasons, item => item.Contains("not verified", StringComparison.Ordinal));
        Assert.Contains(preferredMismatch.IncompatibilityReasons, item => item.Contains("preferred GPU adapter", StringComparison.Ordinal));
        Assert.Contains(resolution.IncompatibilityReasons, item => item.Contains("resolution differs", StringComparison.Ordinal));
        Assert.Contains(camera.IncompatibilityReasons, item => item.Contains("camera configuration differs", StringComparison.Ordinal));
        Assert.Contains(trajectory.IncompatibilityReasons, item => item.Contains("camera configuration differs", StringComparison.Ordinal));
        var missingTrajectory = HardwareComparison.Compare(GpuRun("GPU", verified: true, trajectory: " "), GpuRun("GPU 2", verified: true, trajectory: " "));
        Assert.Contains(missingTrajectory.MeasurementLimitations, item => item.Contains("camera scenario or trajectory is missing", StringComparison.Ordinal));
    }

    [Fact]
    public void GpuMeshFingerprintMismatchIsRejected()
    {
        var comparison = HardwareComparison.Compare(GpuRun("GPU A", verified: true), GpuRun("GPU B", verified: true, meshFingerprint: "mesh-b"));

        Assert.Contains(comparison.IncompatibilityReasons, item => item.Contains("mesh fingerprint", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GpuScenarioAndOutputMetadataMustMatchPersistedWorkload()
    {
        var run = GpuRun("GPU A", verified: true);
        var metadata = JsonNode.Parse(run.GpuMetadata!.Value.GetRawText())!.AsObject();
        metadata["mesh"]!["sourceWidth"] = 64;
        var conflictingScenario = run with { GpuMetadata = JsonSerializer.SerializeToElement(metadata) };
        var output = run.Measurements[0].Output! with { VertexCount = 99 };
        var conflictingOutput = run with { Measurements = [run.Measurements[0] with { Output = output }] };

        var scenarioComparison = HardwareComparison.Compare(conflictingScenario, run);
        var outputComparison = HardwareComparison.Compare(conflictingOutput, run);

        Assert.Contains(scenarioComparison.IncompatibilityReasons, item => item.Contains("GPU mesh width conflicts", StringComparison.Ordinal));
        Assert.Contains(outputComparison.IncompatibilityReasons, item => item.Contains("mesh counts conflict", StringComparison.Ordinal));
    }

    [Fact]
    public void StabilityComparisonRequiresMatchingGcAndCycleConfigurationAndNoCleanupFailures()
    {
        var baseline = StabilityRun();
        var gcMismatch = HardwareComparison.Compare(baseline, StabilityRun(gcMode: "natural"));
        var cycleMismatch = HardwareComparison.Compare(baseline, StabilityRun(requestedCycles: 4));
        var cleanupFailure = HardwareComparison.Compare(baseline, StabilityRun(cleanupFailure: true));

        Assert.Contains(gcMismatch.IncompatibilityReasons, item => item.Contains("GC methodology differs", StringComparison.Ordinal));
        Assert.Contains(cycleMismatch.IncompatibilityReasons, item => item.Contains("cycle configuration differs", StringComparison.Ordinal));
        Assert.Contains(cleanupFailure.IncompatibilityReasons, item => item.Contains("cleanup failures", StringComparison.Ordinal));
    }

    [Fact]
    public void MissingPostCleanupObservationsRemainInsufficientEvidence()
    {
        var run = StabilityRun();
        var metadata = JsonNode.Parse(run.StabilityMetadata!.Value.GetRawText())!.AsObject();
        metadata["cycles"]![0]!["afterCleanup"]!["managedHeapBytes"] = null;
        var incomplete = run with { StabilityMetadata = JsonSerializer.SerializeToElement(metadata) };

        var comparison = HardwareComparison.Compare(incomplete, StabilityRun());

        Assert.Equal("insufficient-evidence", comparison.CompatibilityStatus);
        Assert.Contains(comparison.MeasurementLimitations, item => item.Contains("post-cleanup", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void StabilityGrowthMetricsKeepBytesAndTheilSenValues()
    {
        var comparison = HardwareComparison.Compare(StabilityRun(), StabilityRun());

        Assert.Equal("compatible", comparison.CompatibilityStatus);
        Assert.Equal(1024L, comparison.Stability!.PostCleanupManagedHeapGrowthBytesA);
        Assert.Equal(64L, comparison.Stability.PostCleanupPrivateMemoryGrowthBytesB);
        Assert.Equal(100L, comparison.Stability.PostCleanupManagedHeapInitialBytesA);
        Assert.Equal(1124L, comparison.Stability.PostCleanupManagedHeapFinalBytesA);
        Assert.Equal(3, comparison.Stability.PostCleanupManagedHeapMeasurementCountA);
        Assert.Equal(512, comparison.Stability.ManagedHeapTheilSenGrowthBytesPerCycleA);
        Assert.Equal(32, comparison.Stability.PrivateMemoryTheilSenGrowthBytesPerCycleA);
        Assert.Contains(comparison.MeasurementLimitations, item => item.Contains("does not prove a memory leak", StringComparison.Ordinal));
    }

    [Fact]
    public void StabilityRunnerScenarioMeasurementSettingDoesNotReplaceCycleCount()
    {
        var run = StabilityRun();
        Assert.Equal(1, run.Scenario.MeasuredIterations);
        Assert.Equal(3, run.Summary.RequestedMeasurements);

        var comparison = HardwareComparison.Compare(run, run);

        Assert.Equal("compatible", comparison.CompatibilityStatus);
        Assert.True(comparison.MeasurementProtocolEquivalent);
        Assert.Equal(3, comparison.Stability!.RequestedCyclesA);
    }

    [Fact]
    public void StabilityTheilSenSlopeMustMatchRawPostCleanupObservations()
    {
        var run = StabilityRun();
        var metadata = JsonNode.Parse(run.StabilityMetadata!.Value.GetRawText())!.AsObject();
        metadata["postCleanupManagedHeap"]!["theilSenGrowthBytesPerCycle"] = 12.5;
        var forged = run with { StabilityMetadata = JsonSerializer.SerializeToElement(metadata) };

        var comparison = HardwareComparison.Compare(forged, run);

        Assert.Equal("incompatible", comparison.CompatibilityStatus);
        Assert.Contains(comparison.IncompatibilityReasons, item => item.Contains("Theil-Sen slope", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ComparisonJsonRoundTripsAndDoesNotOverwriteExistingFiles()
    {
        string path = Path.Combine(Path.GetTempPath(), $"mopr-comparison-{Guid.NewGuid():N}.json");
        try
        {
            var comparison = HardwareComparison.Compare(CpuRun(BaseScenario, [10, 20]), CpuRun(BaseScenario, [5, 15]));
            await HardwareComparisonJson.WriteAsync(path, comparison, TestContext.Current.CancellationToken);
            var read = await HardwareComparisonJson.ReadAsync(path, TestContext.Current.CancellationToken);

            Assert.Equal(1, read.SchemaVersion);
            Assert.Equal(comparison.Category, read.Category);
            Assert.Equal(comparison.Cpu!.RatioBtoA, read.Cpu!.RatioBtoA);
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
            Assert.True(json.RootElement.TryGetProperty("cpu", out _));
            Assert.False(json.RootElement.TryGetProperty("measurements", out _));
            Assert.False(json.RootElement.TryGetProperty("scenario", out _));
            await Assert.ThrowsAsync<IOException>(() => HardwareComparisonJson.WriteAsync(path, comparison, TestContext.Current.CancellationToken));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ComparisonJsonRejectsCompatibleDocumentsWithoutMatchingScenarioEvidence()
    {
        string path = Path.Combine(Path.GetTempPath(), $"mopr-comparison-forged-{Guid.NewGuid():N}.json");
        try
        {
            var comparison = HardwareComparison.Compare(CpuRun(BaseScenario, [10, 20]), CpuRun(BaseScenario, [5, 15])) with
            {
                ScenarioB = new("different-scenario", BaseScenario.Workload.ToString(), BaseScenario.Dataset)
            };

            await Assert.ThrowsAsync<InvalidDataException>(() =>
                HardwareComparisonJson.WriteAsync(path, comparison, TestContext.Current.CancellationToken));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ComparisonJsonRejectsUnsupportedSchema()
    {
        string path = Path.Combine(Path.GetTempPath(), $"mopr-comparison-invalid-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "{\"schemaVersion\":2}", TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidDataException>(() => HardwareComparisonJson.ReadAsync(path, TestContext.Current.CancellationToken));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ComparisonJsonRejectsInvalidJsonMissingRequiredPropertiesAndPreCancelledReads()
    {
        string path = Path.Combine(Path.GetTempPath(), $"mopr-comparison-malformed-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, "{", TestContext.Current.CancellationToken);
            await Assert.ThrowsAnyAsync<JsonException>(() => HardwareComparisonJson.ReadAsync(path, TestContext.Current.CancellationToken));

            var comparison = HardwareComparison.Compare(CpuRun(BaseScenario, [10, 20]), CpuRun(BaseScenario, [5, 15]));
            string complete = JsonSerializer.Serialize(comparison, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            JsonNode missing = JsonNode.Parse(complete)!;
            missing.AsObject().Remove("workloadEquivalent");
            await File.WriteAllTextAsync(path, missing.ToJsonString(), TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidDataException>(() => HardwareComparisonJson.ReadAsync(path, TestContext.Current.CancellationToken));

            using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            cancelled.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => HardwareComparisonJson.ReadAsync(path, cancelled.Token));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ComparisonJsonRejectsNonFiniteCpuValuesAndPreservesNullMetrics()
    {
        string path = Path.Combine(Path.GetTempPath(), $"mopr-comparison-nonfinite-{Guid.NewGuid():N}.json");
        try
        {
            var valid = HardwareComparison.Compare(CpuRun(BaseScenario, [10, 20]), CpuRun(BaseScenario, [5, 15]));
            var nonFinite = valid with { Cpu = valid.Cpu! with { RatioBtoA = double.NaN } };
            await Assert.ThrowsAsync<InvalidDataException>(() => HardwareComparisonJson.WriteAsync(path, nonFinite, TestContext.Current.CancellationToken));

            var insufficient = HardwareComparison.Compare(CpuRun(BaseScenario, [10, 20], fingerprint: null), CpuRun(BaseScenario, [5, 15], fingerprint: null));
            await HardwareComparisonJson.WriteAsync(path, insufficient, TestContext.Current.CancellationToken);
            var read = await HardwareComparisonJson.ReadAsync(path, TestContext.Current.CancellationToken);
            Assert.Equal("insufficient-evidence", read.CompatibilityStatus);
            Assert.Null(read.Cpu!.RatioBtoA);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ExistingBenchmarkSchemasOneThroughFourRemainReadable()
    {
        string path = Path.Combine(Path.GetTempPath(), $"mopr-benchmark-schemas-{Guid.NewGuid():N}.json");
        try
        {
            await BenchmarkJson.WriteAsync(path, CpuRun(BaseScenario, [10, 20]), TestContext.Current.CancellationToken);
            string original = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
            foreach (int schema in new[] { 1, 2, 3, 4 })
            {
                var json = JsonNode.Parse(original)!.AsObject();
                json["schemaVersion"] = schema;
                await File.WriteAllTextAsync(path, json.ToJsonString(), TestContext.Current.CancellationToken);
                var read = await BenchmarkJson.ReadAsync(path, TestContext.Current.CancellationToken);
                Assert.Equal(schema, read.SchemaVersion);
            }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task ComparisonCliReadsExistingResultsAndWritesVersionedOutput()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"mopr-comparison-cli-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string inputA = Path.Combine(directory, "a.json");
        string inputB = Path.Combine(directory, "b.json");
        string output = Path.Combine(directory, "comparison.json");
        try
        {
            await BenchmarkJson.WriteAsync(inputA, CpuRun(BaseScenario, [10, 20]), TestContext.Current.CancellationToken);
            await BenchmarkJson.WriteAsync(inputB, CpuRun(BaseScenario, [5, 15]), TestContext.Current.CancellationToken);
            foreach (string input in new[] { inputA, inputB })
            {
                var legacy = JsonNode.Parse(await File.ReadAllTextAsync(input, TestContext.Current.CancellationToken))!.AsObject();
                legacy["schemaVersion"] = 1;
                legacy.Remove("summary");
                legacy.Remove("isSuccessful");
                await File.WriteAllTextAsync(input, legacy.ToJsonString(), TestContext.Current.CancellationToken);
            }
            var startInfo = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            startInfo.ArgumentList.Add(typeof(BenchmarkRunner).Assembly.Location);
            startInfo.ArgumentList.Add("--compare");
            startInfo.ArgumentList.Add(inputA);
            startInfo.ArgumentList.Add(inputB);
            startInfo.ArgumentList.Add("--output");
            startInfo.ArgumentList.Add(output);
            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start the benchmark comparison CLI.");
            Task<string> stdout = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            Task<string> stderr = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);

            Assert.Equal(0, process.ExitCode);
            Assert.Contains("compatible", await stdout);
            Assert.Equal(string.Empty, await stderr);
            var comparison = await HardwareComparisonJson.ReadAsync(output, TestContext.Current.CancellationToken);
            Assert.Equal("compatible", comparison.CompatibilityStatus);
            Assert.Equal(1, comparison.SchemaVersion);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task ComparisonCliRejectsMalformedBenchmarkJsonWithoutWritingOutput()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"mopr-comparison-malformed-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string inputA = Path.Combine(directory, "a.json");
        string inputB = Path.Combine(directory, "b.json");
        string output = Path.Combine(directory, "comparison.json");
        try
        {
            await File.WriteAllTextAsync(inputA, "{", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(inputB, "{}", TestContext.Current.CancellationToken);
            var startInfo = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            startInfo.ArgumentList.Add(typeof(BenchmarkRunner).Assembly.Location);
            startInfo.ArgumentList.Add("--compare");
            startInfo.ArgumentList.Add(inputA);
            startInfo.ArgumentList.Add(inputB);
            startInfo.ArgumentList.Add("--output");
            startInfo.ArgumentList.Add(output);
            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start the benchmark comparison CLI.");
            Task<string> stdout = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            Task<string> stderr = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);

            Assert.Equal(2, process.ExitCode);
            Assert.False(File.Exists(output));
            Assert.NotEmpty(await stderr);
            Assert.Equal(string.Empty, await stdout);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task ComparisonCliReturnsDistinctIncompatibleAndInsufficientEvidenceExitCodes()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"mopr-comparison-exit-codes-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string inputA = Path.Combine(directory, "a.json");
        string inputB = Path.Combine(directory, "b.json");
        try
        {
            await BenchmarkJson.WriteAsync(inputA, CpuRun(BaseScenario, [10, 20]), TestContext.Current.CancellationToken);
            await BenchmarkJson.WriteAsync(inputB, CpuRun(BaseScenario with { Width = BaseScenario.Width + 1 }, [5, 15]), TestContext.Current.CancellationToken);
            var incompatible = await RunComparisonCliAsync(inputA, inputB, Path.Combine(directory, "incompatible.json"));
            Assert.Equal(1, incompatible.ExitCode);
            Assert.Contains("incompatible", incompatible.StandardOutput);

            File.Delete(inputB);
            await BenchmarkJson.WriteAsync(inputB, CpuRun(BaseScenario, [5, 15], fingerprint: null), TestContext.Current.CancellationToken);
            var insufficient = await RunComparisonCliAsync(inputA, inputB, Path.Combine(directory, "insufficient.json"));
            Assert.Equal(3, insufficient.ExitCode);
            Assert.Contains("insufficient-evidence", insufficient.StandardOutput);
            Assert.Contains("Limitation:", insufficient.StandardOutput);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task ComparisonCliRejectsMissingInputsAndUnsupportedBenchmarkSchemas()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"mopr-comparison-invalid-input-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string inputA = Path.Combine(directory, "a.json");
        string inputB = Path.Combine(directory, "b.json");
        string output = Path.Combine(directory, "comparison.json");
        try
        {
            var missing = await RunComparisonCliAsync(inputA, inputB, output);
            Assert.Equal(2, missing.ExitCode);
            Assert.Contains("does not exist", missing.StandardError);
            Assert.False(File.Exists(output));

            await BenchmarkJson.WriteAsync(inputA, CpuRun(BaseScenario, [10, 20]), TestContext.Current.CancellationToken);
            var unsupported = JsonNode.Parse(await File.ReadAllTextAsync(inputA, TestContext.Current.CancellationToken))!.AsObject();
            unsupported["schemaVersion"] = 99;
            await File.WriteAllTextAsync(inputA, unsupported.ToJsonString(), TestContext.Current.CancellationToken);
            await BenchmarkJson.WriteAsync(inputB, CpuRun(BaseScenario, [5, 15]), TestContext.Current.CancellationToken);
            var invalidSchema = await RunComparisonCliAsync(inputA, inputB, output);
            Assert.Equal(2, invalidSchema.ExitCode);
            Assert.Contains("unsupported schema", invalidSchema.StandardError);
            Assert.False(File.Exists(output));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task ComparisonCliRejectsIdenticalInputsAndExistingOutputWithoutOverwriting()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"mopr-comparison-conflicts-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string inputA = Path.Combine(directory, "a.json");
        string inputB = Path.Combine(directory, "b.json");
        string output = Path.Combine(directory, "comparison.json");
        try
        {
            await BenchmarkJson.WriteAsync(inputA, CpuRun(BaseScenario, [10, 20]), TestContext.Current.CancellationToken);
            await BenchmarkJson.WriteAsync(inputB, CpuRun(BaseScenario, [5, 15]), TestContext.Current.CancellationToken);
            var identical = await RunComparisonCliAsync(inputA, inputA, output);
            Assert.Equal(2, identical.ExitCode);
            Assert.Contains("must be different", identical.StandardError);
            Assert.False(File.Exists(output));

            await File.WriteAllTextAsync(output, "preserve", TestContext.Current.CancellationToken);
            var conflict = await RunComparisonCliAsync(inputA, inputB, output);
            Assert.Equal(2, conflict.ExitCode);
            Assert.Contains("will not be overwritten", conflict.StandardError);
            Assert.Equal("preserve", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public void ComparisonCommandArgumentsRequireTwoInputsAndOneOutput()
    {
        var command = HardwareComparisonCommandArguments.Parse(["--compare", "desktop.json", "laptop.json", "--output", "comparison.json"]);

        Assert.Equal("desktop.json", command.FileA);
        Assert.Equal("laptop.json", command.FileB);
        Assert.Equal("comparison.json", command.OutputPath);
        Assert.Throws<ArgumentException>(() => HardwareComparisonCommandArguments.Parse(["--compare", "only-one.json", "--output", "out.json"]));
        Assert.Throws<ArgumentException>(() => HardwareComparisonCommandArguments.Parse(["--compare", "a.json", "b.json"]));
        Assert.Throws<ArgumentException>(() => HardwareComparisonCommandArguments.Parse(["--compare", "a.json", "b.json", "--output", "x.json", "--output", "y.json"]));
    }

    private static async Task<(int ExitCode, string StandardOutput, string StandardError)> RunComparisonCliAsync(
        string inputA, string inputB, string output)
    {
        var startInfo = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        startInfo.ArgumentList.Add(typeof(BenchmarkRunner).Assembly.Location);
        startInfo.ArgumentList.Add("--compare");
        startInfo.ArgumentList.Add(inputA);
        startInfo.ArgumentList.Add(inputB);
        startInfo.ArgumentList.Add("--output");
        startInfo.ArgumentList.Add(output);
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start the benchmark comparison CLI.");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        Task<string> stderr = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, await stdout, await stderr);
    }

    private static BenchmarkRunResult CpuRun(BenchmarkScenario scenario, double[] elapsed, string hardwareName = "Test CPU", string? fingerprint = "same")
    {
        var measurements = elapsed.Select((value, index) => Measurement(MeasurementStatus.Succeeded, value, fingerprint, index + 1)).ToArray();
        var summary = MeasurementSummary.From(measurements, scenario.MeasuredIterations);
        var hardware = HardwareMetadata.Collect(new HardwareMetadataOverrides { CpuModel = hardwareName });
        return new(2, DateTimeOffset.UnixEpoch, "Release", hardware, scenario, null, measurements, summary, summary.IsComplete);
    }

    private static BenchmarkMeasurement Measurement(MeasurementStatus status, double? elapsed, string? fingerprint, int iteration = 1)
    {
        var output = new BenchmarkOutput(1, 1, FingerprintAlgorithm: fingerprint is null ? null : "sha256-test-v1",
            ContentFingerprint: fingerprint, ValidationPassed: true);
        return new("measured", iteration, status, elapsed, null, null, null, null, null, null, null, null, null, output,
            status == MeasurementStatus.Failed ? "InvalidOperationException" : null, status == MeasurementStatus.Failed ? "failed" : null);
    }

    private static BenchmarkRunResult GpuRun(string adapterName, bool verified, int width = 1920, string camera = "rotation",
        double callbackInterval = 10, string meshFingerprint = "mesh-a", string? preferredAdapter = null,
        bool? preferredAdapterMatched = null, string trajectory = "deterministic trajectory")
    {
        var scenario = BaseScenario with
        {
            ScenarioId = "gpu.small.sphere",
            Workload = BenchmarkWorkloadKind.Mc33Extraction,
            Dataset = "sphere",
            Algorithm = "MarchingCubesExtractor.Extract:sphere",
            IsoValue = 0,
            MeasuredIterations = 1
        };
        var metadata = JsonSerializer.SerializeToElement(new
        {
            requestedRenderingWidth = width,
            requestedRenderingHeight = 1080,
            actualRenderingWidth = width,
            actualRenderingHeight = 1080,
            frameRateLimiting = "VSync/default driver behavior",
            adapter = new { adapterName, adapterIdentifier = $"id-{adapterName}", driverVersion = "test-driver", activeAdapterVerified = verified, configuredPreferredAdapter = preferredAdapter, preferredAdapterMatched },
            mesh = new
            {
                scenarioId = scenario.ScenarioId,
                dataset = scenario.Dataset,
                sourceWidth = scenario.Width,
                sourceHeight = scenario.Height,
                sourceDepth = scenario.Depth,
                voxelSpacing = new { x = scenario.Spacing.X, y = scenario.Spacing.Y, z = scenario.Spacing.Z },
                orientationX = new { x = scenario.OrientationX.X, y = scenario.OrientationX.Y, z = scenario.OrientationX.Z },
                orientationY = new { x = scenario.OrientationY.X, y = scenario.OrientationY.Y, z = scenario.OrientationY.Z },
                orientationZ = new { x = scenario.OrientationZ.X, y = scenario.OrientationZ.Y, z = scenario.OrientationZ.Z },
                isoValue = scenario.IsoValue,
                maximumVertices = scenario.MaximumVertices,
                maximumTriangles = scenario.MaximumTriangles,
                maximumVoxelBytes = scenario.MaximumVoxelBytes,
                fingerprintAlgorithm = "sha256-little-endian-v1",
                meshFingerprint,
                vertexCount = 100,
                triangleCount = 200
            }
        });
        var frameStatistics = new
        {
            frameCount = 4,
            medianFrameTimeMilliseconds = callbackInterval,
            p95FrameTimeMilliseconds = callbackInterval + 85,
            p99FrameTimeMilliseconds = callbackInterval + 90
        };
        var details = JsonSerializer.SerializeToElement(new
        {
            cameraScenario = camera,
            cameraTrajectory = trajectory,
            frameCount = 4,
            measurementDurationMilliseconds = 1000,
            frameStatistics
        });
        var output = new BenchmarkOutput(width, 1080, 100, 200, FingerprintAlgorithm: "sha256-little-endian-v1",
            ContentFingerprint: meshFingerprint, ValidationPassed: true, GpuDetails: details);
        var measurements = new[]
        {
            new BenchmarkMeasurement("measured", 1, MeasurementStatus.Succeeded, 1000, null, null, null, null, null, null, null, null, null, output, null, null)
        };
        return new(3, DateTimeOffset.UnixEpoch, "Release", HardwareMetadata.Collect(), scenario, null, measurements,
            MeasurementSummary.From(measurements, 1), true, GpuMetadata: metadata);
    }

    private static BenchmarkRunResult StabilityRun(string gcMode = "controlled-post-cleanup", int requestedCycles = 3, bool cleanupFailure = false)
    {
        var scenario = BaseScenario with { MeasuredIterations = 1 };
        var measurements = Enumerable.Range(1, requestedCycles).Select(index => Measurement(MeasurementStatus.Succeeded, 10 + index, "same", index)).ToArray();
        long[] managedSamples = Enumerable.Range(0, requestedCycles).Select(index => 100L + index * 512).ToArray();
        long[] privateSamples = Enumerable.Range(0, requestedCycles).Select(index => 100L + index * 32).ToArray();
        var growth = new { initialBytes = managedSamples[0], finalBytes = managedSamples[^1], absoluteGrowthBytes = managedSamples[^1] - managedSamples[0], theilSenGrowthBytesPerCycle = 512d, measurementCount = requestedCycles, method = "Theil-Sen post-cleanup trend", classification = "growth-observed" };
        var privateGrowth = new { initialBytes = privateSamples[0], finalBytes = privateSamples[^1], absoluteGrowthBytes = privateSamples[^1] - privateSamples[0], theilSenGrowthBytesPerCycle = 32d, measurementCount = requestedCycles, method = "Theil-Sen post-cleanup trend", classification = "growth-observed" };
        var cycles = Enumerable.Range(1, requestedCycles).Select(index => new
        {
            cycle = index,
            status = cleanupFailure && index == 1 ? "failed" : "succeeded",
            cleanupFailures = cleanupFailure && index == 1 ? new[] { "dispose failed" } : Array.Empty<string>(),
            afterCleanup = new
            {
                managedHeapBytes = managedSamples[index - 1],
                processPrivateMemoryBytes = privateSamples[index - 1]
            }
        }).ToArray();
        var metadata = JsonSerializer.SerializeToElement(new
        {
            executionProfile = requestedCycles switch { 3 => "smoke", 20 => "standard", 100 => "extended", _ => "custom" },
            requestedCycleCount = requestedCycles,
            completedCycleCount = requestedCycles,
            successfulCycleCount = cleanupFailure ? requestedCycles - 1 : requestedCycles,
            failedCycleCount = cleanupFailure ? 1 : 0,
            cancelledCycleCount = 0,
            garbageCollectionMode = gcMode,
            garbageCollectionMethodology = gcMode == "natural" ? "natural method" : "controlled method",
            isComplete = !cleanupFailure,
            cycles,
            postCleanupManagedHeap = growth,
            postCleanupProcessPrivateMemory = privateGrowth,
            measurementLimitations = new[] { "process-wide observations" }
        });
        return new(4, DateTimeOffset.UnixEpoch, "Release", HardwareMetadata.Collect(), scenario, null, measurements,
            MeasurementSummary.From(measurements, requestedCycles), !cleanupFailure, StabilityMetadata: metadata);
    }
}
