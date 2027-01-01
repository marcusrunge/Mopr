using System.Text.Json;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public static class HardwareComparison
{
    public const int CurrentSchemaVersion = 1;

    private const string CallbackLimitation = "GPU frame values are Helix render-host callback observations, not GPU execution times or independently verified physical display presentation FPS.";
    private const string TelemetryLimitation = "GPU utilization and VRAM telemetry is system-wide per-adapter data, not process-specific VRAM.";
    private const string StabilityLimitation = "Positive post-cleanup growth does not prove a memory leak; stable or negative growth does not prove leak freedom.";

    public static HardwareComparisonResult Compare(BenchmarkRunResult? machineA, BenchmarkRunResult? machineB)
    {
        ArgumentNullException.ThrowIfNull(machineA);
        ArgumentNullException.ThrowIfNull(machineB);
        if (machineA.Scenario is null || machineB.Scenario is null || machineA.Hardware is null || machineB.Hardware is null ||
            machineA.Summary is null || machineB.Summary is null)
            throw new InvalidDataException("Benchmark inputs must contain scenario, hardware, and measurement summary data.");

        var reasons = new List<string>();
        var limitations = new List<string>();
        ValidateRun(machineA, "Machine A", reasons, limitations);
        ValidateRun(machineB, "Machine B", reasons, limitations);

        string categoryA = Category(machineA.SchemaVersion);
        string categoryB = Category(machineB.SchemaVersion);
        if (categoryA != categoryB)
            reasons.Add($"Benchmark result categories differ: {categoryA} versus {categoryB}.");

        BenchmarkScenario scenarioA = machineA.Scenario;
        BenchmarkScenario scenarioB = machineB.Scenario;
        bool workloadEquivalent = CompareScenarios(scenarioA, scenarioB, reasons);
        bool protocolEquivalent = scenarioA.WarmupIterations == scenarioB.WarmupIterations &&
                                  scenarioA.MeasuredIterations == scenarioB.MeasuredIterations;
        if (!protocolEquivalent)
            limitations.Add($"Measurement iteration protocol differs: machine A has {scenarioA.WarmupIterations} warm-up and {scenarioA.MeasuredIterations} measured iterations; machine B has {scenarioB.WarmupIterations} warm-up and {scenarioB.MeasuredIterations} measured iterations.");

        ValidateFingerprints(machineA, "Machine A", reasons, limitations);
        ValidateFingerprints(machineB, "Machine B", reasons, limitations);
        ValidateFingerprintPair(machineA, machineB, reasons, limitations);

        CpuComparisonMetrics? cpu = null;
        GpuCallbackComparisonMetrics? gpu = null;
        StabilityComparisonMetrics? stability = null;
        if (categoryA is "cpu" or "legacy")
        {
            cpu = BuildCpuMetrics(machineA, machineB, reasons, limitations);
            protocolEquivalent &= machineA.Summary.RequestedMeasurements == machineB.Summary.RequestedMeasurements;
        }
        else if (categoryA == "gpu-callback")
        {
            gpu = BuildGpuMetrics(machineA, machineB, reasons, limitations);
            protocolEquivalent &= machineA.Summary.RequestedMeasurements == machineB.Summary.RequestedMeasurements;
            if (gpu is not null && gpu.CameraScenarioA != gpu.CameraScenarioB)
            {
                reasons.Add($"GPU camera scenarios differ: '{gpu.CameraScenarioA ?? "unavailable"}' versus '{gpu.CameraScenarioB ?? "unavailable"}'.");
                workloadEquivalent = false;
            }
        }
        else if (categoryA == "stability")
        {
            stability = BuildStabilityMetrics(machineA, machineB, reasons, limitations, out bool stabilityProtocolEquivalent);
            protocolEquivalent = stabilityProtocolEquivalent;
            limitations.Add(StabilityLimitation);
        }

        if (reasons.Count != 0)
        {
            if (cpu is not null) cpu = cpu with { RatioBtoA = null };
            limitations.Add("Performance ratios are withheld whenever an incompatibility is present.");
        }

        if (categoryA == "gpu-callback")
        {
            limitations.Add(CallbackLimitation);
            limitations.Add(TelemetryLimitation);
            if (gpu?.FrameRateLimitingA is { } limitingA && gpu.FrameRateLimitingB is { } limitingB &&
                !string.Equals(limitingA, limitingB, StringComparison.Ordinal))
                limitations.Add("Frame-rate limiting descriptions differ; inspect driver, VSync, and system settings before interpreting callback-frequency differences.");
            else
                limitations.Add(gpu?.FrameRateLimitingA ?? gpu?.FrameRateLimitingB ?? "Frame-rate limiting was not reported; callback frequency may be constrained by runtime, driver, VSync, or display configuration.");
        }

        return new HardwareComparisonResult(
            CurrentSchemaVersion,
            DateTimeOffset.UtcNow,
            machineA.Hardware,
            machineB.Hardware,
            ScenarioIdentity(scenarioA),
            ScenarioIdentity(scenarioB),
            categoryA == categoryB ? categoryA : $"{categoryA}-vs-{categoryB}",
            reasons.Count == 0 ? "compatible" : "incompatible",
            workloadEquivalent,
            protocolEquivalent,
            reasons.Distinct(StringComparer.Ordinal).ToArray(),
            cpu,
            gpu,
            stability,
            limitations.Distinct(StringComparer.Ordinal).ToArray());
    }

    private static HardwareComparisonScenario ScenarioIdentity(BenchmarkScenario scenario) =>
        new(scenario.ScenarioId, scenario.Workload.ToString(), scenario.Dataset);

    private static string Category(int schemaVersion) => schemaVersion switch
    {
        1 => "legacy",
        2 => "cpu",
        3 => "gpu-callback",
        4 => "stability",
        _ => $"unsupported-schema-{schemaVersion}"
    };

    private static void ValidateRun(BenchmarkRunResult result, string label, List<string> reasons, List<string> limitations)
    {
        if (result.SchemaVersion is not (1 or 2 or 3 or 4))
            reasons.Add($"{label} uses unsupported benchmark schema version {result.SchemaVersion}.");
        if (!result.IsSuccessful) reasons.Add($"{label} benchmark run is not successful.");
        if (result.Summary is null)
        {
            reasons.Add($"{label} has no measurement summary.");
            return;
        }
        if (!result.Summary.IsComplete) reasons.Add($"{label} benchmark run is incomplete.");
        if (result.Summary.FailureCount > 0) reasons.Add($"{label} contains failed measurements.");
        if (result.Summary.CancellationCount > 0) reasons.Add($"{label} contains cancelled measurements.");
        if (result.Summary.RequestedMeasurements < 0)
        {
            reasons.Add($"{label} requested measurement count is invalid.");
            return;
        }
        if (result.Measurements is null)
        {
            reasons.Add($"{label} has no measurement collection.");
            return;
        }
        if (result.Measurements.Any(item => item is null))
        {
            reasons.Add($"{label} contains a null measurement record.");
            return;
        }

        var measured = result.Measurements.Where(item => item.Phase == "measured").ToArray();
        int validSuccessfulCount = measured.Count(item => item.Status == MeasurementStatus.Succeeded &&
            item.Output?.ValidationPassed != false && item.ElapsedMilliseconds is { } elapsed && double.IsFinite(elapsed) && elapsed >= 0);
        if (validSuccessfulCount == 0) reasons.Add($"{label} contains no valid successful measured samples.");
        if (validSuccessfulCount != result.Summary.SuccessfulMeasurements)
            reasons.Add($"{label} measurement summary successful count does not match the valid measured samples.");
        if (measured.Length != result.Summary.CompletedMeasurements)
            reasons.Add($"{label} measurement summary completed count does not match the measured records.");
        if (result.Measurements.Count(item => item.Status == MeasurementStatus.Failed) != result.Summary.FailureCount ||
            result.Measurements.Count(item => item.Status == MeasurementStatus.Cancelled) != result.Summary.CancellationCount)
            reasons.Add($"{label} measurement summary failure/cancellation counts do not match the recorded statuses.");
        if (MeasurementSummary.From(result.Measurements, result.Summary.RequestedMeasurements) != result.Summary)
            reasons.Add($"{label} measurement summary values do not match the recorded measurement data.");
        foreach (var measurement in measured)
        {
            if (!Enum.IsDefined(measurement.Status))
                reasons.Add($"{label} contains an unknown measurement status.");
            if (measurement.ElapsedMilliseconds is { } elapsed && (!double.IsFinite(elapsed) || elapsed < 0))
                reasons.Add($"{label} contains a non-finite or negative elapsed measurement.");
            if (measurement.Status == MeasurementStatus.Failed)
                reasons.Add($"{label} contains a failed measured sample.");
            if (measurement.Status == MeasurementStatus.Cancelled)
                reasons.Add($"{label} contains a cancelled measured sample.");
        }
        if (result.Summary.MedianElapsedMilliseconds is { } median && (!double.IsFinite(median) || median < 0))
            reasons.Add($"{label} median elapsed time is non-finite or negative.");
    }

    private static bool CompareScenarios(BenchmarkScenario a, BenchmarkScenario b, List<string> reasons)
    {
        bool equal = true;
        void RequireSame<T>(T first, T second, string name)
        {
            if (EqualityComparer<T>.Default.Equals(first, second)) return;
            reasons.Add($"Scenario {name} differs: '{first}' versus '{second}'.");
            equal = false;
        }

        RequireSame(a.ScenarioId, b.ScenarioId, "identifier");
        RequireSame(a.Workload, b.Workload, "workload");
        RequireSame(a.Dataset, b.Dataset, "dataset");
        RequireSame(a.Width, b.Width, "width");
        RequireSame(a.Height, b.Height, "height");
        RequireSame(a.Depth, b.Depth, "depth");
        RequireSame(a.Spacing, b.Spacing, "voxel spacing");
        RequireSame(a.Origin, b.Origin, "origin");
        RequireSame(a.OrientationX, b.OrientationX, "orientation X");
        RequireSame(a.OrientationY, b.OrientationY, "orientation Y");
        RequireSame(a.OrientationZ, b.OrientationZ, "orientation Z");
        RequireSame(a.Algorithm, b.Algorithm, "algorithm");
        RequireSame(a.Interpolation, b.Interpolation, "interpolation");
        RequireSame(a.OutputWidth, b.OutputWidth, "output width");
        RequireSame(a.OutputHeight, b.OutputHeight, "output height");
        RequireSame(a.IsoValue, b.IsoValue, "isovalue");
        RequireSame(a.Plane, b.Plane, "MPR plane");
        RequireSame(a.PlanePixelSpacingX, b.PlanePixelSpacingX, "plane pixel spacing X");
        RequireSame(a.PlanePixelSpacingY, b.PlanePixelSpacingY, "plane pixel spacing Y");
        RequireSame(a.MaximumVoxelBytes, b.MaximumVoxelBytes, "voxel resource budget");
        RequireSame(a.MaximumVertices, b.MaximumVertices, "vertex resource budget");
        RequireSame(a.MaximumTriangles, b.MaximumTriangles, "triangle resource budget");
        try { a.Validate(); }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            reasons.Add($"Machine A scenario configuration is invalid: {exception.Message}");
            equal = false;
        }
        try { b.Validate(); }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            reasons.Add($"Machine B scenario configuration is invalid: {exception.Message}");
            equal = false;
        }
        return equal;
    }

    private static CpuComparisonMetrics BuildCpuMetrics(BenchmarkRunResult a, BenchmarkRunResult b, List<string> reasons, List<string> limitations)
    {
        double? medianA = ValidNonNegative(a.Summary.MedianElapsedMilliseconds);
        double? medianB = ValidNonNegative(b.Summary.MedianElapsedMilliseconds);
        double? madA = ValidNonNegative(a.Summary.MedianAbsoluteDeviationMilliseconds);
        double? madB = ValidNonNegative(b.Summary.MedianAbsoluteDeviationMilliseconds);
        if (medianA is null) limitations.Add("Machine A CPU median is unavailable or invalid.");
        if (medianB is null) limitations.Add("Machine B CPU median is unavailable or invalid.");
        if (madA is null || madB is null) limitations.Add("One or both CPU median absolute deviations are unavailable or invalid.");
        if (a.Summary.SuccessfulMeasurements != a.Summary.RequestedMeasurements || b.Summary.SuccessfulMeasurements != b.Summary.RequestedMeasurements)
            limitations.Add($"Successful/requested iteration counts differ or are incomplete: A {a.Summary.SuccessfulMeasurements}/{a.Summary.RequestedMeasurements}; B {b.Summary.SuccessfulMeasurements}/{b.Summary.RequestedMeasurements}.");

        double? ratio = medianA is > 0 && medianB.HasValue ? medianB.Value / medianA.Value : null;
        if (medianA == 0) limitations.Add("RatioBtoA is unavailable because machine A's median is zero.");
        else if (medianA is null || medianB is null) limitations.Add("RatioBtoA is unavailable because a valid median is missing.");
        else if (ratio is { } value && !double.IsFinite(value))
        {
            ratio = null;
            limitations.Add("RatioBtoA is unavailable because the calculated ratio is non-finite.");
        }

        return new(medianA, medianB, madA, madB,
            a.Summary.SuccessfulMeasurements, b.Summary.SuccessfulMeasurements,
            a.Summary.RequestedMeasurements, b.Summary.RequestedMeasurements,
            a.Summary.CompletedMeasurements, b.Summary.CompletedMeasurements, reasons.Count == 0 ? ratio : null);
    }

    private static double? ValidNonNegative(double? value) => value is { } number && double.IsFinite(number) && number >= 0 ? number : null;

    private static void ValidateFingerprints(BenchmarkRunResult result, string label, List<string> reasons, List<string> limitations)
    {
        if (result.Measurements is null || result.Measurements.Any(item => item is null))
        {
            limitations.Add($"{label} deterministic fingerprints cannot be checked because its measurement collection is missing or malformed.");
            return;
        }
        var outputs = result.Measurements.Where(item => item.Phase == "measured" && item.Status == MeasurementStatus.Succeeded)
            .Select(item => item.Output).Where(output => output is not null).ToArray();
        if (outputs.Length == 0)
        {
            limitations.Add($"{label} has no successful output fingerprints to validate.");
            return;
        }
        if (outputs.Any(output => output!.ValidationPassed == false))
            reasons.Add($"{label} contains an output that failed deterministic validation.");
        string[] algorithms = outputs.Select(output => output!.FingerprintAlgorithm).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).ToArray()!;
        string[] fingerprints = outputs.Select(output => output!.ContentFingerprint).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).ToArray()!;
        if (algorithms.Length == 0 || fingerprints.Length == 0 || outputs.Any(output =>
                string.IsNullOrWhiteSpace(output!.FingerprintAlgorithm) || string.IsNullOrWhiteSpace(output.ContentFingerprint)))
            limitations.Add($"{label} is missing a deterministic fingerprint algorithm or content fingerprint.");
        if (algorithms.Length > 1 || fingerprints.Length > 1)
            reasons.Add($"{label} contains conflicting deterministic output fingerprints.");
        if (outputs.Any(output => output!.ValidationPassed is null))
            limitations.Add($"{label} output validation status is not recorded for every successful measurement.");
    }

    private static void ValidateFingerprintPair(BenchmarkRunResult a, BenchmarkRunResult b, List<string> reasons, List<string> limitations)
    {
        var fingerprintA = SingleFingerprint(a);
        var fingerprintB = SingleFingerprint(b);
        if (fingerprintA is null || fingerprintB is null)
        {
            limitations.Add("Cross-machine deterministic output fingerprint equivalence could not be verified because one or both fingerprints are missing or conflicting.");
            return;
        }
        if (fingerprintA.Value.Algorithm != fingerprintB.Value.Algorithm || fingerprintA.Value.Content != fingerprintB.Value.Content)
            reasons.Add("Deterministic output fingerprints or fingerprint algorithms differ between machines.");
    }

    private static (string Algorithm, string Content)? SingleFingerprint(BenchmarkRunResult result)
    {
        if (result.Measurements is null || result.Measurements.Any(item => item is null)) return null;
        var fingerprints = result.Measurements.Where(item => item.Phase == "measured" && item.Status == MeasurementStatus.Succeeded)
            .Select(item => item.Output)
            .Where(output => !string.IsNullOrWhiteSpace(output?.FingerprintAlgorithm) && !string.IsNullOrWhiteSpace(output.ContentFingerprint))
            .Select(output => (output!.FingerprintAlgorithm!, output.ContentFingerprint!)).Distinct().ToArray();
        return fingerprints.Length == 1 ? fingerprints[0] : null;
    }

    private static GpuCallbackComparisonMetrics? BuildGpuMetrics(BenchmarkRunResult a, BenchmarkRunResult b, List<string> reasons, List<string> limitations)
    {
        var gpuA = ReadGpuRun(a, "Machine A", reasons, limitations);
        var gpuB = ReadGpuRun(b, "Machine B", reasons, limitations);
        if (gpuA is null || gpuB is null) return null;

        if (gpuA.ActualWidth is null or <= 0 || gpuA.ActualHeight is null or <= 0 || gpuB.ActualWidth is null or <= 0 || gpuB.ActualHeight is null or <= 0 ||
            gpuA.RequestedWidth is null or <= 0 || gpuA.RequestedHeight is null or <= 0 || gpuB.RequestedWidth is null or <= 0 || gpuB.RequestedHeight is null or <= 0)
            reasons.Add("GPU requested or actual rendering resolution is missing or invalid.");
        else if (gpuA.ActualWidth != gpuB.ActualWidth || gpuA.ActualHeight != gpuB.ActualHeight ||
                 gpuA.RequestedWidth != gpuB.RequestedWidth || gpuA.RequestedHeight != gpuB.RequestedHeight)
            reasons.Add($"GPU rendering resolution differs: A requested/actual {gpuA.RequestedWidth}x{gpuA.RequestedHeight}/{gpuA.ActualWidth}x{gpuA.ActualHeight}; B requested/actual {gpuB.RequestedWidth}x{gpuB.RequestedHeight}/{gpuB.ActualWidth}x{gpuB.ActualHeight}.");
        if (gpuA.MeshFingerprint is not null && gpuB.MeshFingerprint is not null && gpuA.MeshFingerprint != gpuB.MeshFingerprint)
            reasons.Add("GPU mesh fingerprints differ.");
        if (gpuA.VertexCount is null or < 0 || gpuA.TriangleCount is null or < 0 || gpuB.VertexCount is null or < 0 || gpuB.TriangleCount is null or < 0)
            reasons.Add("GPU mesh vertex or triangle counts are missing or invalid.");
        else if (gpuA.VertexCount != gpuB.VertexCount || gpuA.TriangleCount != gpuB.TriangleCount)
            reasons.Add("GPU mesh vertex or triangle counts differ.");
        if (gpuA.Adapter.ActiveAdapterVerified != true) reasons.Add("Machine A active GPU adapter is not verified.");
        if (gpuB.Adapter.ActiveAdapterVerified != true) reasons.Add("Machine B active GPU adapter is not verified.");
        if (gpuA.Adapter.ConfiguredPreferredAdapter is not null && gpuA.Adapter.PreferredAdapterMatched != true)
            reasons.Add("Machine A did not verify a match for its configured preferred GPU adapter.");
        if (gpuB.Adapter.ConfiguredPreferredAdapter is not null && gpuB.Adapter.PreferredAdapterMatched != true)
            reasons.Add("Machine B did not verify a match for its configured preferred GPU adapter.");
        if (gpuA.CallbackCount is null or 0 || gpuB.CallbackCount is null or 0)
            reasons.Add("GPU callback measurements are missing for one or both machines.");
        if (gpuA.MedianInterval is null || gpuA.P95Interval is null || gpuA.P99Interval is null || gpuA.CallbackFrequency is null ||
            gpuB.MedianInterval is null || gpuB.P95Interval is null || gpuB.P99Interval is null || gpuB.CallbackFrequency is null)
            limitations.Add("One or more GPU callback interval percentiles or callback-frequency values are unavailable.");

        return new(gpuA.Adapter, gpuB.Adapter,
            gpuA.ActualWidth, gpuA.ActualHeight, gpuB.ActualWidth, gpuB.ActualHeight,
            gpuA.CameraScenario, gpuB.CameraScenario,
            gpuA.MeshFingerprint, gpuB.MeshFingerprint,
            gpuA.VertexCount, gpuB.VertexCount, gpuA.TriangleCount, gpuB.TriangleCount,
            gpuA.CallbackCount, gpuB.CallbackCount,
            gpuA.MedianInterval, gpuB.MedianInterval, gpuA.P95Interval, gpuB.P95Interval,
            gpuA.P99Interval, gpuB.P99Interval, gpuA.CallbackFrequency, gpuB.CallbackFrequency,
            gpuA.FrameRateLimiting, gpuB.FrameRateLimiting);
    }

    private sealed record GpuRunData(GpuAdapterComparisonMetadata Adapter, int? RequestedWidth, int? RequestedHeight,
        int? ActualWidth, int? ActualHeight, string? MeshFingerprint, int? VertexCount, int? TriangleCount,
        string? CameraScenario, int? CallbackCount, double? MedianInterval, double? P95Interval, double? P99Interval,
        double? CallbackFrequency, string? FrameRateLimiting);

    private sealed record GpuIteration(string? CameraScenario, string? CameraTrajectory, int? CallbackCount,
        double? DurationMilliseconds, double? MedianInterval, double? P95Interval, double? P99Interval);

    private static GpuRunData? ReadGpuRun(BenchmarkRunResult run, string label, List<string> reasons, List<string> limitations)
    {
        if (run.Measurements is null || run.Measurements.Any(item => item is null))
        {
            reasons.Add($"{label} GPU measurements are missing or malformed.");
            return null;
        }
        if (run.GpuMetadata is not { } metadata || metadata.ValueKind != JsonValueKind.Object ||
            !TryGet(metadata, "adapter", out var adapterJson) || adapterJson.ValueKind != JsonValueKind.Object ||
            !TryGet(metadata, "mesh", out var meshJson) || meshJson.ValueKind != JsonValueKind.Object)
        {
            reasons.Add($"{label} GPU run metadata, adapter metadata, or mesh metadata is missing.");
            return null;
        }
        var adapter = new GpuAdapterComparisonMetadata(String(adapterJson, "adapterName"), String(adapterJson, "adapterIdentifier"),
            String(adapterJson, "driverVersion"), Boolean(adapterJson, "activeAdapterVerified"),
            String(adapterJson, "configuredPreferredAdapter"), NullableBoolean(adapterJson, "preferredAdapterMatched"));
        if (adapter.AdapterName is null || adapter.AdapterIdentifier is null)
            limitations.Add($"{label} GPU adapter identity is incomplete.");
        string? meshFingerprint = String(meshJson, "meshFingerprint");
        if (meshFingerprint is null) limitations.Add($"{label} GPU mesh fingerprint is missing.");
        var iterations = new List<GpuIteration>();
        foreach (var measurement in run.Measurements.Where(item => item.Phase == "measured" && item.Status == MeasurementStatus.Succeeded))
        {
            if (measurement.Output?.GpuDetails is not { } details || details.ValueKind != JsonValueKind.Object ||
                !TryGet(details, "frameStatistics", out var statistics) || statistics.ValueKind != JsonValueKind.Object)
            {
                reasons.Add($"{label} has a successful GPU iteration without per-iteration frame details.");
                continue;
            }
            var iteration = new GpuIteration(String(details, "cameraScenario"), String(details, "cameraTrajectory"),
                Integer(details, "frameCount"), Number(details, "measurementDurationMilliseconds"),
                Number(statistics, "medianFrameTimeMilliseconds"), Number(statistics, "p95FrameTimeMilliseconds"),
                Number(statistics, "p99FrameTimeMilliseconds"));
            if (iteration.CallbackCount is null || iteration.CallbackCount < 2 || iteration.DurationMilliseconds is not { } duration ||
                !double.IsFinite(duration) || duration <= 0)
                reasons.Add($"{label} GPU iteration has invalid callback count or duration.");
            iterations.Add(iteration);
            if (measurement.Output.ContentFingerprint is { } outputFingerprint && meshFingerprint is not null && outputFingerprint != meshFingerprint)
                reasons.Add($"{label} GPU iteration output fingerprint conflicts with its run mesh fingerprint.");
        }
        var cameraScenarios = iterations.Select(item => item.CameraScenario).Where(value => value is not null).Distinct(StringComparer.Ordinal).ToArray();
        var trajectories = iterations.Select(item => item.CameraTrajectory).Where(value => value is not null).Distinct(StringComparer.Ordinal).ToArray();
        if (cameraScenarios.Length > 1 || trajectories.Length > 1)
            reasons.Add($"{label} uses inconsistent camera scenarios or trajectories across GPU iterations.");
        int? callbackCount = iterations.Any(item => item.CallbackCount.HasValue) ? iterations.Sum(item => item.CallbackCount ?? 0) : null;
        double? totalDuration = iterations.Any(item => item.DurationMilliseconds.HasValue) ? iterations.Sum(item => item.DurationMilliseconds ?? 0) : null;
        double? frequency = callbackCount.HasValue && totalDuration is > 0 ? callbackCount.Value * 1000d / totalDuration.Value : null;
        if (frequency is { } frequencyValue && !double.IsFinite(frequencyValue)) frequency = null;
        return new(adapter,
            Integer(metadata, "requestedRenderingWidth"), Integer(metadata, "requestedRenderingHeight"),
            Integer(metadata, "actualRenderingWidth"), Integer(metadata, "actualRenderingHeight"),
            meshFingerprint, Integer(meshJson, "vertexCount"), Integer(meshJson, "triangleCount"),
            cameraScenarios.SingleOrDefault(), callbackCount,
            Median(iterations.Select(item => item.MedianInterval)), Median(iterations.Select(item => item.P95Interval)),
            Median(iterations.Select(item => item.P99Interval)), frequency, String(metadata, "frameRateLimiting"));
    }

    private static StabilityComparisonMetrics? BuildStabilityMetrics(BenchmarkRunResult a, BenchmarkRunResult b,
        List<string> reasons, List<string> limitations, out bool protocolEquivalent)
    {
        protocolEquivalent = false;
        if (a.StabilityMetadata is not { } metadataA || metadataA.ValueKind != JsonValueKind.Object ||
            b.StabilityMetadata is not { } metadataB || metadataB.ValueKind != JsonValueKind.Object)
        {
            reasons.Add("Schema v4 stability metadata is missing or invalid for one or both machines.");
            return null;
        }

        string? profileA = String(metadataA, "executionProfile"), profileB = String(metadataB, "executionProfile");
        int? requestedA = Integer(metadataA, "requestedCycleCount"), requestedB = Integer(metadataB, "requestedCycleCount");
        string? gcA = String(metadataA, "garbageCollectionMode"), gcB = String(metadataB, "garbageCollectionMode");
        string? methodA = String(metadataA, "garbageCollectionMethodology"), methodB = String(metadataB, "garbageCollectionMethodology");
        ValidateStabilityCounts(metadataA, "Machine A", reasons);
        ValidateStabilityCounts(metadataB, "Machine B", reasons);
        if (profileA is null || profileB is null || string.IsNullOrWhiteSpace(methodA) || string.IsNullOrWhiteSpace(methodB) ||
            gcA is not ("natural" or "controlled-post-cleanup") || gcB is not ("natural" or "controlled-post-cleanup"))
            reasons.Add("Stability execution profile or GC methodology is missing or unsupported.");
        protocolEquivalent = profileA == profileB && requestedA == requestedB && gcA == gcB && methodA == methodB;
        if (gcA != gcB || methodA != methodB)
            reasons.Add($"Stability GC methodology differs: machine A '{gcA ?? "unavailable"}' and machine B '{gcB ?? "unavailable"}'.");
        if (profileA != profileB || requestedA != requestedB)
            reasons.Add($"Stability cycle configuration differs: machine A profile/count '{profileA ?? "unavailable"}'/{requestedA?.ToString() ?? "unavailable"}; machine B '{profileB ?? "unavailable"}'/{requestedB?.ToString() ?? "unavailable"}.");

        AppendLimitations(metadataA, limitations);
        AppendLimitations(metadataB, limitations);
        CheckCleanupFailures(metadataA, "Machine A", reasons);
        CheckCleanupFailures(metadataB, "Machine B", reasons);

        var managedA = Growth(metadataA, "postCleanupManagedHeap", "theilSenGrowthBytesPerCycle");
        var managedB = Growth(metadataB, "postCleanupManagedHeap", "theilSenGrowthBytesPerCycle");
        var privateA = Growth(metadataA, "postCleanupProcessPrivateMemory", "theilSenGrowthBytesPerCycle");
        var privateB = Growth(metadataB, "postCleanupProcessPrivateMemory", "theilSenGrowthBytesPerCycle");
        if (managedA.Growth is null || managedB.Growth is null || privateA.Growth is null || privateB.Growth is null)
            limitations.Add("One or more post-cleanup memory growth measurements are unavailable; byte units and values are not synthesized.");
        return new(profileA, profileB, requestedA, requestedB,
            Integer(metadataA, "completedCycleCount"), Integer(metadataB, "completedCycleCount"),
            Integer(metadataA, "successfulCycleCount"), Integer(metadataB, "successfulCycleCount"),
            Integer(metadataA, "failedCycleCount"), Integer(metadataB, "failedCycleCount"),
            Integer(metadataA, "cancelledCycleCount"), Integer(metadataB, "cancelledCycleCount"),
            gcA, gcB,
            managedA.Growth, managedB.Growth, privateA.Growth, privateB.Growth,
            managedA.Slope, managedB.Slope, privateA.Slope, privateB.Slope);
    }

    private static void ValidateStabilityCounts(JsonElement metadata, string label, List<string> reasons)
    {
        int? requested = Integer(metadata, "requestedCycleCount");
        int? completed = Integer(metadata, "completedCycleCount");
        int? successful = Integer(metadata, "successfulCycleCount");
        int? failed = Integer(metadata, "failedCycleCount");
        int? cancelled = Integer(metadata, "cancelledCycleCount");
        int actualRecords = TryGet(metadata, "cycles", out var cycles) && cycles.ValueKind == JsonValueKind.Array ? cycles.GetArrayLength() : -1;
        if (Boolean(metadata, "isComplete") != true || requested is null || completed != actualRecords ||
            completed != requested || successful != requested || failed != 0 || cancelled != 0)
            reasons.Add($"{label} stability cycle counts are missing, inconsistent, or incomplete.");
    }

    private static (long? Growth, double? Slope) Growth(JsonElement metadata, string property, string slopeProperty)
    {
        if (!TryGet(metadata, property, out var value) || value.ValueKind != JsonValueKind.Object) return (null, null);
        return (Long(value, "absoluteGrowthBytes"), Number(value, slopeProperty));
    }

    private static void CheckCleanupFailures(JsonElement metadata, string label, List<string> reasons)
    {
        if (!TryGet(metadata, "cycles", out var cycles) || cycles.ValueKind != JsonValueKind.Array) return;
        int failed = 0;
        foreach (var cycle in cycles.EnumerateArray())
            if (TryGet(cycle, "cleanupFailures", out var failures) && failures.ValueKind == JsonValueKind.Array && failures.GetArrayLength() > 0) failed++;
        if (failed > 0) reasons.Add($"{label} stability run contains {failed} cycle(s) with cleanup failures.");
    }

    private static void AppendLimitations(JsonElement metadata, List<string> limitations)
    {
        if (!TryGet(metadata, "measurementLimitations", out var values) || values.ValueKind != JsonValueKind.Array) return;
        foreach (var value in values.EnumerateArray())
            if (value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())) limitations.Add(value.GetString()!);
    }

    private static double? Median(IEnumerable<double?> values)
    {
        double[] sorted = values.Where(value => value.HasValue && double.IsFinite(value.Value) && value.Value >= 0)
            .Select(value => value!.Value).Order().ToArray();
        if (sorted.Length == 0) return null;
        int middle = sorted.Length / 2;
        return (sorted.Length & 1) == 1 ? sorted[middle] : sorted[middle - 1] + (sorted[middle] - sorted[middle - 1]) / 2;
    }

    private static bool TryGet(JsonElement element, string property, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object) return element.TryGetProperty(property, out value);
        value = default;
        return false;
    }

    private static string? String(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Integer(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.TryGetInt32(out int number) ? number : null;

    private static long? Long(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.TryGetInt64(out long number) ? number : null;

    private static double? Number(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.TryGetDouble(out double number) && double.IsFinite(number) ? number : null;

    private static bool? Boolean(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;

    private static bool? NullableBoolean(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;
}
