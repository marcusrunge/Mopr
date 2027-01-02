using System.Text.Json;
using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public static class HardwareComparison
{
    public const int CurrentSchemaVersion = 1;

    private const string CallbackLimitation = "GPU frame values are Helix render-host callback observations, not GPU execution times or independently verified physical display presentation FPS.";
    private const string CallbackAggregationLimitation = "Callback percentiles are medians of the per-repetition interval percentiles, not percentiles pooled across every callback interval.";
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
        bool evidenceSufficient = true;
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

        ValidateFingerprints(machineA, "Machine A", reasons, limitations, ref evidenceSufficient);
        ValidateFingerprints(machineB, "Machine B", reasons, limitations, ref evidenceSufficient);
        ValidateFingerprintPair(machineA, machineB, reasons, limitations, ref evidenceSufficient);

        CpuComparisonMetrics? cpu = null;
        GpuCallbackComparisonMetrics? gpu = null;
        StabilityComparisonMetrics? stability = null;
        if (categoryA is "cpu" or "legacy")
        {
            cpu = BuildCpuMetrics(machineA, machineB, reasons, limitations, ref evidenceSufficient);
            protocolEquivalent &= machineA.Summary.RequestedMeasurements == machineB.Summary.RequestedMeasurements;
        }
        else if (categoryA == "gpu-callback")
        {
            gpu = BuildGpuMetrics(machineA, machineB, reasons, limitations, ref evidenceSufficient);
            protocolEquivalent &= machineA.Summary.RequestedMeasurements == machineB.Summary.RequestedMeasurements;
            if (gpu is not null && (gpu.CameraScenarioA != gpu.CameraScenarioB || gpu.CameraTrajectoryA != gpu.CameraTrajectoryB))
            {
                reasons.Add($"GPU camera configuration differs: scenario '{gpu.CameraScenarioA ?? "unavailable"}'/'{gpu.CameraScenarioB ?? "unavailable"}', trajectory '{gpu.CameraTrajectoryA ?? "unavailable"}'/'{gpu.CameraTrajectoryB ?? "unavailable"}'.");
                workloadEquivalent = false;
            }
            if (machineA.Summary.RequestedMeasurements != machineB.Summary.RequestedMeasurements)
                limitations.Add("GPU repetition counts differ.");
            protocolEquivalent = false;
            evidenceSufficient = false;
            limitations.Add("Schema v3 GPU run metadata does not persist requested warm-up duration or requested per-repetition measurement duration; GPU measurement protocol equivalence cannot be verified from actual elapsed durations alone.");
        }
        else if (categoryA == "stability")
        {
            stability = BuildStabilityMetrics(machineA, machineB, reasons, limitations, out bool stabilityProtocolEquivalent, ref evidenceSufficient);
            protocolEquivalent = stabilityProtocolEquivalent;
            limitations.Add(StabilityLimitation);
        }

        if (!protocolEquivalent)
        {
            evidenceSufficient = false;
            if (categoryA is "cpu" or "legacy")
                limitations.Add("CPU measurement protocol differs or is incomplete; measurement count, warm-up, and measured iteration settings must match.");
        }
        string compatibilityStatus = reasons.Count != 0 ? "incompatible" : evidenceSufficient ? "compatible" : "insufficient-evidence";
        if (compatibilityStatus != "compatible")
        {
            if (cpu is not null) cpu = cpu with { RatioBtoA = null };
            if (reasons.Count != 0) limitations.Add("Performance ratios are withheld whenever an incompatibility is present.");
            else limitations.Add("Verified performance ratios are withheld because the comparison evidence or measurement protocol is incomplete.");
        }

        if (categoryA == "gpu-callback")
        {
            limitations.Add(CallbackLimitation);
            limitations.Add(CallbackAggregationLimitation);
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
            compatibilityStatus,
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
        if (result.SchemaVersion != 4 && result.Summary.RequestedMeasurements != result.Scenario.MeasuredIterations)
            reasons.Add($"{label} summary requested measurement count does not match the scenario configuration.");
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

    private static CpuComparisonMetrics BuildCpuMetrics(BenchmarkRunResult a, BenchmarkRunResult b, List<string> reasons, List<string> limitations, ref bool evidenceSufficient)
    {
        double? medianA = ValidNonNegative(a.Summary.MedianElapsedMilliseconds);
        double? medianB = ValidNonNegative(b.Summary.MedianElapsedMilliseconds);
        double? madA = ValidNonNegative(a.Summary.MedianAbsoluteDeviationMilliseconds);
        double? madB = ValidNonNegative(b.Summary.MedianAbsoluteDeviationMilliseconds);
        if (medianA is null) { limitations.Add("Machine A CPU median is unavailable or invalid."); evidenceSufficient = false; }
        if (medianB is null) { limitations.Add("Machine B CPU median is unavailable or invalid."); evidenceSufficient = false; }
        if (madA is null || madB is null) { limitations.Add("One or both CPU median absolute deviations are unavailable or invalid."); evidenceSufficient = false; }
        if (a.Summary.SuccessfulMeasurements != a.Summary.RequestedMeasurements || b.Summary.SuccessfulMeasurements != b.Summary.RequestedMeasurements)
        {
            limitations.Add($"Successful/requested iteration counts differ or are incomplete: A {a.Summary.SuccessfulMeasurements}/{a.Summary.RequestedMeasurements}; B {b.Summary.SuccessfulMeasurements}/{b.Summary.RequestedMeasurements}.");
            evidenceSufficient = false;
        }

        double? ratio = medianA is > 0 && medianB.HasValue ? medianB.Value / medianA.Value : null;
        if (medianA == 0) limitations.Add("RatioBtoA is unavailable because machine A's median is zero.");
        else if (medianA is null || medianB is null) limitations.Add("RatioBtoA is unavailable because a valid median is missing.");
        else if (ratio is { } value && !double.IsFinite(value))
        {
            ratio = null;
            limitations.Add("RatioBtoA is unavailable because the calculated ratio is non-finite.");
            evidenceSufficient = false;
        }

        return new(medianA, medianB, madA, madB,
            a.Summary.SuccessfulMeasurements, b.Summary.SuccessfulMeasurements,
            a.Summary.RequestedMeasurements, b.Summary.RequestedMeasurements,
            a.Summary.CompletedMeasurements, b.Summary.CompletedMeasurements, reasons.Count == 0 ? ratio : null);
    }

    private static double? ValidNonNegative(double? value) => value is { } number && double.IsFinite(number) && number >= 0 ? number : null;

    private static void ValidateFingerprints(BenchmarkRunResult result, string label, List<string> reasons, List<string> limitations, ref bool evidenceSufficient)
    {
        if (result.Measurements is null || result.Measurements.Any(item => item is null))
        {
            limitations.Add($"{label} deterministic fingerprints cannot be checked because its measurement collection is missing or malformed.");
            evidenceSufficient = false;
            return;
        }
        var successfulMeasurements = result.Measurements.Where(item => item.Phase == "measured" && item.Status == MeasurementStatus.Succeeded).ToArray();
        var outputs = successfulMeasurements.Select(item => item.Output).Where(output => output is not null).ToArray();
        if (outputs.Length != successfulMeasurements.Length)
        {
            limitations.Add($"{label} has successful measurements with no output record to fingerprint.");
            evidenceSufficient = false;
        }
        if (outputs.Length == 0)
        {
            limitations.Add($"{label} has no successful output fingerprints to validate.");
            evidenceSufficient = false;
            return;
        }
        if (outputs.Any(output => output!.ValidationPassed == false))
            reasons.Add($"{label} contains an output that failed deterministic validation.");
        string[] algorithms = outputs.Select(output => output!.FingerprintAlgorithm).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).ToArray()!;
        string[] fingerprints = outputs.Select(output => output!.ContentFingerprint).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).ToArray()!;
        if (algorithms.Length == 0 || fingerprints.Length == 0 || outputs.Any(output =>
                string.IsNullOrWhiteSpace(output!.FingerprintAlgorithm) || string.IsNullOrWhiteSpace(output.ContentFingerprint)))
        {
            limitations.Add($"{label} is missing a deterministic fingerprint algorithm or content fingerprint.");
            evidenceSufficient = false;
        }
        if (algorithms.Length > 1 || fingerprints.Length > 1)
            reasons.Add($"{label} contains conflicting deterministic output fingerprints.");
        if (outputs.Any(output => output!.ValidationPassed is null))
        {
            limitations.Add($"{label} output validation status is not recorded for every successful measurement.");
            evidenceSufficient = false;
        }
    }

    private static void ValidateFingerprintPair(BenchmarkRunResult a, BenchmarkRunResult b, List<string> reasons, List<string> limitations, ref bool evidenceSufficient)
    {
        var fingerprintA = SingleFingerprint(a);
        var fingerprintB = SingleFingerprint(b);
        if (fingerprintA is null || fingerprintB is null)
        {
            limitations.Add("Cross-machine deterministic output fingerprint equivalence could not be verified because one or both fingerprints are missing or conflicting.");
            evidenceSufficient = false;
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

    private static GpuCallbackComparisonMetrics? BuildGpuMetrics(BenchmarkRunResult a, BenchmarkRunResult b, List<string> reasons, List<string> limitations, ref bool evidenceSufficient)
    {
        var gpuA = ReadGpuRun(a, "Machine A", reasons, limitations, ref evidenceSufficient);
        var gpuB = ReadGpuRun(b, "Machine B", reasons, limitations, ref evidenceSufficient);
        if (gpuA is null || gpuB is null) return null;

        if (gpuA.ActualWidth is null or <= 0 || gpuA.ActualHeight is null or <= 0 || gpuB.ActualWidth is null or <= 0 || gpuB.ActualHeight is null or <= 0 ||
            gpuA.RequestedWidth is null or <= 0 || gpuA.RequestedHeight is null or <= 0 || gpuB.RequestedWidth is null or <= 0 || gpuB.RequestedHeight is null or <= 0)
        {
            limitations.Add("GPU requested or actual rendering resolution is missing or invalid.");
            evidenceSufficient = false;
        }
        else if (gpuA.ActualWidth != gpuB.ActualWidth || gpuA.ActualHeight != gpuB.ActualHeight ||
                 gpuA.RequestedWidth != gpuB.RequestedWidth || gpuA.RequestedHeight != gpuB.RequestedHeight)
            reasons.Add($"GPU rendering resolution differs: A requested/actual {gpuA.RequestedWidth}x{gpuA.RequestedHeight}/{gpuA.ActualWidth}x{gpuA.ActualHeight}; B requested/actual {gpuB.RequestedWidth}x{gpuB.RequestedHeight}/{gpuB.ActualWidth}x{gpuB.ActualHeight}.");
        if (gpuA.MeshFingerprint is not null && gpuB.MeshFingerprint is not null && gpuA.MeshFingerprint != gpuB.MeshFingerprint)
            reasons.Add("GPU mesh fingerprints differ.");
        if (gpuA.VertexCount is null or < 0 || gpuA.TriangleCount is null or < 0 || gpuB.VertexCount is null or < 0 || gpuB.TriangleCount is null or < 0)
        {
            limitations.Add("GPU mesh vertex or triangle counts are missing or invalid.");
            evidenceSufficient = false;
        }
        else if (gpuA.VertexCount != gpuB.VertexCount || gpuA.TriangleCount != gpuB.TriangleCount)
            reasons.Add("GPU mesh vertex or triangle counts differ.");
        ValidateGpuAdapter(gpuA.Adapter, "Machine A", reasons, limitations, ref evidenceSufficient);
        ValidateGpuAdapter(gpuB.Adapter, "Machine B", reasons, limitations, ref evidenceSufficient);
        if (gpuA.CallbackCount is null or 0 || gpuB.CallbackCount is null or 0)
        {
            limitations.Add("GPU callback measurements are missing for one or both machines.");
            evidenceSufficient = false;
        }
        if (gpuA.MedianInterval is null || gpuA.P95Interval is null || gpuA.P99Interval is null || gpuA.CallbackFrequency is null ||
            gpuB.MedianInterval is null || gpuB.P95Interval is null || gpuB.P99Interval is null || gpuB.CallbackFrequency is null)
        {
            limitations.Add("One or more GPU callback interval percentiles or callback-frequency values are unavailable.");
            evidenceSufficient = false;
        }

        return new(gpuA.Adapter, gpuB.Adapter,
            gpuA.ActualWidth, gpuA.ActualHeight, gpuB.ActualWidth, gpuB.ActualHeight,
            gpuA.CameraScenario, gpuB.CameraScenario,
            gpuA.MeshFingerprint, gpuB.MeshFingerprint,
            gpuA.VertexCount, gpuB.VertexCount, gpuA.TriangleCount, gpuB.TriangleCount,
            gpuA.CallbackCount, gpuB.CallbackCount,
            gpuA.MedianInterval, gpuB.MedianInterval, gpuA.P95Interval, gpuB.P95Interval,
            gpuA.P99Interval, gpuB.P99Interval, gpuA.CallbackFrequency, gpuB.CallbackFrequency,
            gpuA.FrameRateLimiting, gpuB.FrameRateLimiting, gpuA.CameraTrajectory, gpuB.CameraTrajectory,
            gpuA.MedianDuration, gpuB.MedianDuration);
    }

    private static void ValidateGpuAdapter(GpuAdapterComparisonMetadata adapter, string label, List<string> reasons,
        List<string> limitations, ref bool evidenceSufficient)
    {
        if (string.IsNullOrWhiteSpace(adapter.AdapterName) || string.IsNullOrWhiteSpace(adapter.AdapterIdentifier))
        {
            limitations.Add($"{label} GPU adapter identity is incomplete.");
            evidenceSufficient = false;
        }
        if (adapter.ActiveAdapterVerified == false) reasons.Add($"{label} active GPU adapter is not verified.");
        else if (adapter.ActiveAdapterVerified is null)
        {
            limitations.Add($"{label} active GPU adapter verification is unavailable.");
            evidenceSufficient = false;
        }
        if (adapter.ConfiguredPreferredAdapter is not null && adapter.PreferredAdapterMatched == false)
            reasons.Add($"{label} did not match its configured preferred GPU adapter.");
        else if (adapter.ConfiguredPreferredAdapter is not null && adapter.PreferredAdapterMatched is null)
        {
            limitations.Add($"{label} preferred GPU adapter match status is unavailable.");
            evidenceSufficient = false;
        }
    }

    private static void ValidateGpuMeshScenario(BenchmarkScenario scenario, JsonElement mesh, string label,
        List<string> reasons, List<string> limitations, ref bool evidenceSufficient)
    {
        bool missingMetadata = false;
        void RequireSame(object? actual, object expected, string field)
        {
            if (actual is null)
            {
                limitations.Add($"{label} GPU mesh {field} is missing.");
                missingMetadata = true;
            }
            else if (!Equals(actual, expected))
                reasons.Add($"{label} GPU mesh {field} conflicts with the benchmark scenario.");
        }

        RequireSame(String(mesh, "scenarioId"), scenario.ScenarioId, "scenario identifier");
        RequireSame(String(mesh, "dataset"), scenario.Dataset, "dataset");
        RequireSame(Integer(mesh, "sourceWidth"), (int?)scenario.Width, "width");
        RequireSame(Integer(mesh, "sourceHeight"), (int?)scenario.Height, "height");
        RequireSame(Integer(mesh, "sourceDepth"), (int?)scenario.Depth, "depth");
        RequireSame(Integer(mesh, "maximumVertices"), (int?)scenario.MaximumVertices, "vertex budget");
        RequireSame(Integer(mesh, "maximumTriangles"), (int?)scenario.MaximumTriangles, "triangle budget");
        RequireSame(Long(mesh, "maximumVoxelBytes"), (long?)scenario.MaximumVoxelBytes, "voxel budget");
        if (scenario.IsoValue is { } isoValue) RequireSame(Number(mesh, "isoValue"), isoValue, "isovalue");
        else
        {
            limitations.Add($"{label} GPU mesh isovalue cannot be checked because the benchmark scenario has no isovalue.");
            missingMetadata = true;
        }
        RequireSameVector(mesh, "voxelSpacing", scenario.Spacing, label, reasons, limitations, ref evidenceSufficient);
        RequireSameVector(mesh, "orientationX", scenario.OrientationX, label, reasons, limitations, ref evidenceSufficient);
        RequireSameVector(mesh, "orientationY", scenario.OrientationY, label, reasons, limitations, ref evidenceSufficient);
        RequireSameVector(mesh, "orientationZ", scenario.OrientationZ, label, reasons, limitations, ref evidenceSufficient);
        if (missingMetadata) evidenceSufficient = false;
        if (scenario.Origin != new Vector3D(0, 0, 0))
            reasons.Add($"{label} GPU mesh origin differs from the renderer's fixed zero-origin source volume.");
    }

    private static void RequireSameVector(JsonElement mesh, string property, Vector3D expected, string label,
        List<string> reasons, List<string> limitations, ref bool evidenceSufficient)
    {
        if (!TryGet(mesh, property, out var vector) || vector.ValueKind != JsonValueKind.Object ||
            Number(vector, "x") is not { } x || Number(vector, "y") is not { } y || Number(vector, "z") is not { } z)
        {
            limitations.Add($"{label} GPU mesh {property} is missing or invalid.");
            evidenceSufficient = false;
            return;
        }
        if (x != expected.X || y != expected.Y || z != expected.Z)
            reasons.Add($"{label} GPU mesh {property} conflicts with the benchmark scenario.");
    }

    private sealed record GpuRunData(GpuAdapterComparisonMetadata Adapter, int? RequestedWidth, int? RequestedHeight,
        int? ActualWidth, int? ActualHeight, string? MeshFingerprint, int? VertexCount, int? TriangleCount,
        string? CameraScenario, string? CameraTrajectory, int? CallbackCount, double? MedianInterval, double? P95Interval, double? P99Interval,
        double? CallbackFrequency, double? MedianDuration, string? FrameRateLimiting);

    private sealed record GpuIteration(string? CameraScenario, string? CameraTrajectory, int? CallbackCount,
        double? DurationMilliseconds, double? MedianInterval, double? P95Interval, double? P99Interval);

    private static GpuRunData? ReadGpuRun(BenchmarkRunResult run, string label, List<string> reasons, List<string> limitations, ref bool evidenceSufficient)
    {
        if (run.Measurements is null || run.Measurements.Any(item => item is null))
        {
            limitations.Add($"{label} GPU measurements are missing or malformed.");
            evidenceSufficient = false;
            return null;
        }
        if (run.GpuMetadata is not { } metadata || metadata.ValueKind != JsonValueKind.Object ||
            !TryGet(metadata, "adapter", out var adapterJson) || adapterJson.ValueKind != JsonValueKind.Object ||
            !TryGet(metadata, "mesh", out var meshJson) || meshJson.ValueKind != JsonValueKind.Object)
        {
            limitations.Add($"{label} GPU run metadata, adapter metadata, or mesh metadata is missing.");
            evidenceSufficient = false;
            return null;
        }
        var adapter = new GpuAdapterComparisonMetadata(String(adapterJson, "adapterName"), String(adapterJson, "adapterIdentifier"),
            String(adapterJson, "driverVersion"), Boolean(adapterJson, "activeAdapterVerified"),
            String(adapterJson, "configuredPreferredAdapter"), NullableBoolean(adapterJson, "preferredAdapterMatched"));
        if (adapter.AdapterName is null || adapter.AdapterIdentifier is null)
        {
            limitations.Add($"{label} GPU adapter identity is incomplete.");
            evidenceSufficient = false;
        }
        ValidateGpuMeshScenario(run.Scenario, meshJson, label, reasons, limitations, ref evidenceSufficient);
        string? meshFingerprint = String(meshJson, "meshFingerprint");
        string? meshFingerprintAlgorithm = String(meshJson, "fingerprintAlgorithm");
        if (string.IsNullOrWhiteSpace(meshFingerprint) || string.IsNullOrWhiteSpace(meshFingerprintAlgorithm))
        {
            limitations.Add($"{label} GPU mesh fingerprint or fingerprint algorithm is missing.");
            evidenceSufficient = false;
        }
        int? vertexCount = Integer(meshJson, "vertexCount"), triangleCount = Integer(meshJson, "triangleCount");
        if (vertexCount is null or < 0 || triangleCount is null or < 0)
        {
            limitations.Add($"{label} GPU mesh vertex or triangle counts are missing or invalid.");
            evidenceSufficient = false;
        }
        var iterations = new List<GpuIteration>();
        foreach (var measurement in run.Measurements.Where(item => item.Phase == "measured" && item.Status == MeasurementStatus.Succeeded))
        {
            if (measurement.Output is not { } output || output.GpuDetails is not { } details || details.ValueKind != JsonValueKind.Object ||
                !TryGet(details, "frameStatistics", out var statistics) || statistics.ValueKind != JsonValueKind.Object)
            {
                limitations.Add($"{label} has a successful GPU iteration without per-iteration frame details.");
                evidenceSufficient = false;
                continue;
            }
            if (vertexCount.HasValue && output.VertexCount != vertexCount || triangleCount.HasValue && output.TriangleCount != triangleCount)
                reasons.Add($"{label} GPU iteration output mesh counts conflict with run mesh metadata.");
            if (!string.IsNullOrWhiteSpace(meshFingerprintAlgorithm) && output.FingerprintAlgorithm is { } outputAlgorithm &&
                !string.Equals(outputAlgorithm, meshFingerprintAlgorithm, StringComparison.Ordinal))
                reasons.Add($"{label} GPU iteration fingerprint algorithm conflicts with run mesh metadata.");
            int? frameStatisticsCount = Integer(statistics, "frameCount");
            var iteration = new GpuIteration(String(details, "cameraScenario"), String(details, "cameraTrajectory"),
                Integer(details, "frameCount"), Number(details, "measurementDurationMilliseconds"),
                Number(statistics, "medianFrameTimeMilliseconds"), Number(statistics, "p95FrameTimeMilliseconds"),
                Number(statistics, "p99FrameTimeMilliseconds"));
            if (iteration.CallbackCount is null || iteration.CallbackCount < 2 || iteration.DurationMilliseconds is not { } duration ||
                !double.IsFinite(duration) || duration <= 0 || frameStatisticsCount != iteration.CallbackCount)
                reasons.Add($"{label} GPU iteration has invalid or inconsistent callback count or duration.");
            if (string.IsNullOrWhiteSpace(iteration.CameraScenario) || string.IsNullOrWhiteSpace(iteration.CameraTrajectory))
            {
                limitations.Add($"{label} GPU camera scenario or trajectory is missing.");
                evidenceSufficient = false;
            }
            if (new[] { iteration.MedianInterval, iteration.P95Interval, iteration.P99Interval }.Any(value => value is { } time && (!double.IsFinite(time) || time <= 0)))
                reasons.Add($"{label} GPU callback interval statistics contain invalid values.");
            if (iteration.MedianInterval is null || iteration.P95Interval is null || iteration.P99Interval is null)
            {
                limitations.Add($"{label} GPU callback interval statistics are incomplete.");
                evidenceSufficient = false;
            }
            iterations.Add(iteration);
            if (output.ContentFingerprint is { } outputFingerprint && meshFingerprint is not null && outputFingerprint != meshFingerprint)
                reasons.Add($"{label} GPU iteration output fingerprint conflicts with its run mesh fingerprint.");
            if (string.IsNullOrWhiteSpace(output.FingerprintAlgorithm) || string.IsNullOrWhiteSpace(output.ContentFingerprint) || output.ValidationPassed is null)
            {
                limitations.Add($"{label} GPU iteration output fingerprint or validation status is missing.");
                evidenceSufficient = false;
            }
        }
        var cameraScenarios = iterations.Select(item => item.CameraScenario).Where(value => value is not null).Distinct(StringComparer.Ordinal).ToArray();
        var trajectories = iterations.Select(item => item.CameraTrajectory).Where(value => value is not null).Distinct(StringComparer.Ordinal).ToArray();
        if (cameraScenarios.Length > 1 || trajectories.Length > 1)
            reasons.Add($"{label} uses inconsistent camera scenarios or trajectories across GPU iterations.");
        int? callbackCount = iterations.Count == 0 ? null : iterations.Sum(item => item.CallbackCount ?? 0);
        double? totalDuration = iterations.Count == 0 ? null : iterations.Sum(item => item.DurationMilliseconds ?? 0);
        double? frequency = callbackCount.HasValue && totalDuration is > 0 ? callbackCount.Value * 1000d / totalDuration.Value : null;
        if (frequency is { } frequencyValue && !double.IsFinite(frequencyValue)) frequency = null;
        string? frameRateLimiting = String(metadata, "frameRateLimiting");
        if (string.IsNullOrWhiteSpace(frameRateLimiting))
        {
            limitations.Add($"{label} frame-rate limiting information is missing.");
            evidenceSufficient = false;
        }
        return new(adapter,
            Integer(metadata, "requestedRenderingWidth"), Integer(metadata, "requestedRenderingHeight"),
            Integer(metadata, "actualRenderingWidth"), Integer(metadata, "actualRenderingHeight"),
            meshFingerprint, vertexCount, triangleCount,
            cameraScenarios.SingleOrDefault(), trajectories.SingleOrDefault(), callbackCount,
            Median(iterations.Select(item => item.MedianInterval)), Median(iterations.Select(item => item.P95Interval)),
            Median(iterations.Select(item => item.P99Interval)), frequency, Median(iterations.Select(item => item.DurationMilliseconds)), frameRateLimiting);
    }

    private sealed record StabilityGrowthData(long? InitialBytes, long? FinalBytes, long? GrowthBytes, double? TheilSenGrowth,
        int? MeasurementCount, string? Method, string? Classification);

    private static StabilityComparisonMetrics? BuildStabilityMetrics(BenchmarkRunResult a, BenchmarkRunResult b,
        List<string> reasons, List<string> limitations, out bool protocolEquivalent, ref bool evidenceSufficient)
    {
        protocolEquivalent = false;
        if (a.StabilityMetadata is not { } metadataA || metadataA.ValueKind != JsonValueKind.Object ||
            b.StabilityMetadata is not { } metadataB || metadataB.ValueKind != JsonValueKind.Object)
        {
            limitations.Add("Schema v4 stability metadata is missing or invalid for one or both machines.");
            evidenceSufficient = false;
            return null;
        }

        string? profileA = String(metadataA, "executionProfile"), profileB = String(metadataB, "executionProfile");
        int? requestedA = Integer(metadataA, "requestedCycleCount"), requestedB = Integer(metadataB, "requestedCycleCount");
        string? gcA = String(metadataA, "garbageCollectionMode"), gcB = String(metadataB, "garbageCollectionMode");
        string? methodA = String(metadataA, "garbageCollectionMethodology"), methodB = String(metadataB, "garbageCollectionMethodology");
        ValidateStabilityCounts(metadataA, "Machine A", reasons, limitations, ref evidenceSufficient);
        ValidateStabilityCounts(metadataB, "Machine B", reasons, limitations, ref evidenceSufficient);
        ValidateStabilitySummary(a, metadataA, "Machine A", reasons);
        ValidateStabilitySummary(b, metadataB, "Machine B", reasons);
        if (!IsValidStabilityProfile(profileA, requestedA) || !IsValidStabilityProfile(profileB, requestedB) ||
            string.IsNullOrWhiteSpace(methodA) || string.IsNullOrWhiteSpace(methodB) ||
            gcA is not ("natural" or "controlled-post-cleanup") || gcB is not ("natural" or "controlled-post-cleanup"))
            reasons.Add("Stability execution profile, cycle count, or GC methodology is missing, inconsistent, or unsupported.");
        protocolEquivalent = profileA == profileB && requestedA == requestedB && gcA == gcB && methodA == methodB;
        if (gcA != gcB || methodA != methodB)
            reasons.Add($"Stability GC methodology differs: machine A '{gcA ?? "unavailable"}' and machine B '{gcB ?? "unavailable"}'.");
        if (profileA != profileB || requestedA != requestedB)
            reasons.Add($"Stability cycle configuration differs: machine A profile/count '{profileA ?? "unavailable"}'/{requestedA?.ToString() ?? "unavailable"}; machine B '{profileB ?? "unavailable"}'/{requestedB?.ToString() ?? "unavailable"}.");

        AppendLimitations(metadataA, limitations, ref evidenceSufficient);
        AppendLimitations(metadataB, limitations, ref evidenceSufficient);
        CheckCleanupFailures(metadataA, "Machine A", reasons);
        CheckCleanupFailures(metadataB, "Machine B", reasons);

        var managedA = Growth(metadataA, "postCleanupManagedHeap", ref evidenceSufficient);
        var managedB = Growth(metadataB, "postCleanupManagedHeap", ref evidenceSufficient);
        var privateA = Growth(metadataA, "postCleanupProcessPrivateMemory", ref evidenceSufficient);
        var privateB = Growth(metadataB, "postCleanupProcessPrivateMemory", ref evidenceSufficient);
        ValidateGrowthObservations(metadataA, "Machine A", "managedHeapBytes", managedA, reasons, limitations, ref evidenceSufficient);
        ValidateGrowthObservations(metadataB, "Machine B", "managedHeapBytes", managedB, reasons, limitations, ref evidenceSufficient);
        ValidateGrowthObservations(metadataA, "Machine A", "processPrivateMemoryBytes", privateA, reasons, limitations, ref evidenceSufficient);
        ValidateGrowthObservations(metadataB, "Machine B", "processPrivateMemoryBytes", privateB, reasons, limitations, ref evidenceSufficient);
        if (managedA.MeasurementCount != requestedA || managedB.MeasurementCount != requestedB ||
            privateA.MeasurementCount != requestedA || privateB.MeasurementCount != requestedB)
        {
            limitations.Add("One or more post-cleanup growth series do not contain a measurement for every requested cycle.");
            evidenceSufficient = false;
        }
        if (managedA.Method is null || managedB.Method is null || privateA.Method is null || privateB.Method is null)
            limitations.Add("One or more post-cleanup growth methodologies are missing.");
        else if (managedA.Method != managedB.Method || privateA.Method != privateB.Method)
            reasons.Add("Post-cleanup resource growth analysis methods differ between machines.");
        return new(profileA, profileB, requestedA, requestedB,
            Integer(metadataA, "completedCycleCount"), Integer(metadataB, "completedCycleCount"),
            Integer(metadataA, "successfulCycleCount"), Integer(metadataB, "successfulCycleCount"),
            Integer(metadataA, "failedCycleCount"), Integer(metadataB, "failedCycleCount"),
            Integer(metadataA, "cancelledCycleCount"), Integer(metadataB, "cancelledCycleCount"),
            gcA, gcB,
            managedA.GrowthBytes, managedB.GrowthBytes, privateA.GrowthBytes, privateB.GrowthBytes,
            managedA.TheilSenGrowth, managedB.TheilSenGrowth, privateA.TheilSenGrowth, privateB.TheilSenGrowth,
            managedA.InitialBytes, managedB.InitialBytes, managedA.FinalBytes, managedB.FinalBytes,
            managedA.MeasurementCount, managedB.MeasurementCount, managedA.Method, managedB.Method,
            privateA.InitialBytes, privateB.InitialBytes, privateA.FinalBytes, privateB.FinalBytes,
            privateA.MeasurementCount, privateB.MeasurementCount, privateA.Method, privateB.Method);
    }

    private static bool IsValidStabilityProfile(string? profile, int? cycles) => profile switch
    {
        "smoke" => cycles == 3,
        "standard" => cycles == 20,
        "extended" => cycles == 100,
        "custom" => cycles is > 0 and <= 1000,
        _ => false
    };

    private static void ValidateStabilityCounts(JsonElement metadata, string label, List<string> reasons,
        List<string> limitations, ref bool evidenceSufficient)
    {
        int? requested = Integer(metadata, "requestedCycleCount");
        int? completed = Integer(metadata, "completedCycleCount");
        int? successful = Integer(metadata, "successfulCycleCount");
        int? failed = Integer(metadata, "failedCycleCount");
        int? cancelled = Integer(metadata, "cancelledCycleCount");
        int actualRecords = TryGet(metadata, "cycles", out var cycles) && cycles.ValueKind == JsonValueKind.Array ? cycles.GetArrayLength() : -1;
        if (Boolean(metadata, "isComplete") != true || requested is null or <= 0 || completed != actualRecords ||
            completed != requested || successful != requested || failed != 0 || cancelled != 0)
            reasons.Add($"{label} stability cycle counts are missing, inconsistent, or incomplete.");
        if (requested is null || !TryGet(metadata, "cycles", out cycles) || cycles.ValueKind != JsonValueKind.Array) return;

        int expectedCycle = 1;
        foreach (var cycle in cycles.EnumerateArray())
        {
            if (Integer(cycle, "cycle") != expectedCycle++ || String(cycle, "status") != "succeeded" ||
                !TryGet(cycle, "cleanupFailures", out var cleanupFailures) || cleanupFailures.ValueKind != JsonValueKind.Array || cleanupFailures.GetArrayLength() != 0)
            {
                reasons.Add($"{label} stability cycle records are incomplete or contain an unsuccessful cycle/cleanup.");
                return;
            }
            if (!TryGet(cycle, "afterCleanup", out var afterCleanup) || afterCleanup.ValueKind != JsonValueKind.Object ||
                Long(afterCleanup, "managedHeapBytes") is not { } managedBytes || managedBytes < 0 ||
                Long(afterCleanup, "processPrivateMemoryBytes") is not { } privateBytes || privateBytes < 0)
            {
                limitations.Add($"{label} has missing or invalid per-cycle post-cleanup memory observations.");
                evidenceSufficient = false;
            }
        }
    }

    private static void ValidateGrowthObservations(JsonElement metadata, string label, string observationName,
        StabilityGrowthData growth, List<string> reasons, List<string> limitations, ref bool evidenceSufficient)
    {
        if (!TryGet(metadata, "cycles", out var cycles) || cycles.ValueKind != JsonValueKind.Array)
        {
            limitations.Add($"{label} {observationName} cycle observations are unavailable.");
            evidenceSufficient = false;
            return;
        }
        var values = new List<long>();
        foreach (var cycle in cycles.EnumerateArray())
        {
            if (!TryGet(cycle, "afterCleanup", out var afterCleanup) || afterCleanup.ValueKind != JsonValueKind.Object ||
                Long(afterCleanup, observationName) is not { } value || value < 0)
            {
                limitations.Add($"{label} has missing or invalid {observationName} post-cleanup observations.");
                evidenceSufficient = false;
                return;
            }
            values.Add(value);
        }
        if (values.Count == 0 || growth.InitialBytes != values[0] || growth.FinalBytes != values[^1] ||
            growth.GrowthBytes is not { } delta || (decimal)values[^1] - values[0] != delta)
        {
            reasons.Add($"{label} {observationName} growth statistics do not match the recorded post-cleanup observations.");
            return;
        }
        if (values.Count >= 3 && growth.TheilSenGrowth is { } recordedSlope &&
            !NearlyEqual(recordedSlope, TheilSenSlope(values)))
            reasons.Add($"{label} {observationName} Theil-Sen slope does not match the recorded post-cleanup observations.");
    }

    private static void ValidateStabilitySummary(BenchmarkRunResult run, JsonElement metadata, string label, List<string> reasons)
    {
        if (Integer(metadata, "requestedCycleCount") != run.Summary.RequestedMeasurements ||
            Integer(metadata, "completedCycleCount") != run.Summary.CompletedMeasurements ||
            Integer(metadata, "successfulCycleCount") != run.Summary.SuccessfulMeasurements ||
            Integer(metadata, "failedCycleCount") != run.Summary.FailureCount ||
            Integer(metadata, "cancelledCycleCount") != run.Summary.CancellationCount)
            reasons.Add($"{label} top-level measurement summary counts conflict with stability cycle counts.");
    }

    private static double TheilSenSlope(IReadOnlyList<long> values)
    {
        var slopes = new List<double>(values.Count * (values.Count - 1) / 2);
        for (int first = 0; first < values.Count - 1; first++)
        for (int second = first + 1; second < values.Count; second++)
            slopes.Add(((double)values[second] - values[first]) / (second - first));
        slopes.Sort();
        int middle = slopes.Count / 2;
        return (slopes.Count & 1) == 1 ? slopes[middle] : slopes[middle - 1] + (slopes[middle] - slopes[middle - 1]) / 2;
    }

    private static bool NearlyEqual(double actual, double expected) =>
        Math.Abs(actual - expected) <= Math.Max(1e-9, Math.Abs(expected) * 1e-12);

    private static StabilityGrowthData Growth(JsonElement metadata, string property, ref bool evidenceSufficient)
    {
        if (!TryGet(metadata, property, out var value) || value.ValueKind != JsonValueKind.Object)
        {
            evidenceSufficient = false;
            return new(null, null, null, null, null, null, null);
        }
        var growth = new StabilityGrowthData(Long(value, "initialBytes"), Long(value, "finalBytes"),
            Long(value, "absoluteGrowthBytes"), Number(value, "theilSenGrowthBytesPerCycle"),
            Integer(value, "measurementCount"), String(value, "method"), String(value, "classification"));
        if (growth.GrowthBytes is null || growth.TheilSenGrowth is null || growth.MeasurementCount is null or < 3 ||
            string.IsNullOrWhiteSpace(growth.Method) || growth.InitialBytes is null || growth.FinalBytes is null)
            evidenceSufficient = false;
        return growth;
    }

    private static void CheckCleanupFailures(JsonElement metadata, string label, List<string> reasons)
    {
        if (!TryGet(metadata, "cycles", out var cycles) || cycles.ValueKind != JsonValueKind.Array) return;
        int failed = 0;
        foreach (var cycle in cycles.EnumerateArray())
            if (TryGet(cycle, "cleanupFailures", out var failures) && failures.ValueKind == JsonValueKind.Array && failures.GetArrayLength() > 0) failed++;
        if (failed > 0) reasons.Add($"{label} stability run contains {failed} cycle(s) with cleanup failures.");
    }

    private static void AppendLimitations(JsonElement metadata, List<string> limitations, ref bool evidenceSufficient)
    {
        if (!TryGet(metadata, "measurementLimitations", out var values) || values.ValueKind != JsonValueKind.Array)
        {
            limitations.Add("Stability measurement limitations are missing from the source result.");
            evidenceSufficient = false;
            return;
        }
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
        TryGet(element, property, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : null;

    private static long? Long(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long number) ? number : null;

    private static double? Number(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) && double.IsFinite(number) ? number : null;

    private static bool? Boolean(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;

    private static bool? NullableBoolean(JsonElement element, string property) =>
        TryGet(element, property, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;
}
