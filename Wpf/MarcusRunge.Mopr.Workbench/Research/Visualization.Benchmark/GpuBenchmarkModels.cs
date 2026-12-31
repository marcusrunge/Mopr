using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;

public sealed record GpuBenchmarkOptions(
    string ScenarioId,
    string CameraScenario,
    int RenderingWidth,
    int RenderingHeight,
    double WarmupSeconds,
    double MeasurementSeconds,
    int Repetitions,
    int TelemetryIntervalMilliseconds = 500,
    string? PreferredAdapter = null,
    string? OutputDirectory = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ScenarioId)) throw new ArgumentException("A GPU scenario ID is required.", nameof(ScenarioId));
        if (CameraScenario is not ("stationary" or "rotation" or "zoom" or "pan"))
            throw new ArgumentException("Camera scenario must be stationary, rotation, zoom, or pan.", nameof(CameraScenario));
        if (RenderingWidth is < 320 or > 7680) throw new ArgumentOutOfRangeException(nameof(RenderingWidth));
        if (RenderingHeight is < 240 or > 4320) throw new ArgumentOutOfRangeException(nameof(RenderingHeight));
        if ((long)RenderingWidth * RenderingHeight > 16_000_000) throw new ArgumentOutOfRangeException(nameof(RenderingWidth), "Rendering resolution exceeds 16 megapixels.");
        if (!double.IsFinite(WarmupSeconds) || WarmupSeconds is < 0 or > 300) throw new ArgumentOutOfRangeException(nameof(WarmupSeconds));
        if (!double.IsFinite(MeasurementSeconds) || MeasurementSeconds is <= 0 or > 3600) throw new ArgumentOutOfRangeException(nameof(MeasurementSeconds));
        if (Repetitions is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(Repetitions));
        if (TelemetryIntervalMilliseconds is < 100 or > 60_000) throw new ArgumentOutOfRangeException(nameof(TelemetryIntervalMilliseconds));
        if (PreferredAdapter is { } adapter && (string.IsNullOrWhiteSpace(adapter) || adapter.Length > 160 || adapter.Any(char.IsControl)))
            throw new ArgumentException("Preferred adapter must be a non-empty printable name.", nameof(PreferredAdapter));
        if (OutputDirectory is { } outputDirectory && (string.IsNullOrWhiteSpace(outputDirectory) || outputDirectory.Length > 1024 || outputDirectory.Any(char.IsControl)))
            throw new ArgumentException("Output directory must be a non-empty printable path.", nameof(OutputDirectory));
    }
}

public sealed record GpuMeshScenario(
    string ScenarioId,
    string Dataset,
    int Width,
    int Height,
    int Depth,
    Vector3D Spacing,
    double IsoValue,
    long MaximumVoxelBytes,
    int MaximumVertices,
    int MaximumTriangles)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ScenarioId) || ScenarioId.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_')))
            throw new ArgumentException("GPU scenario ID contains invalid characters.", nameof(ScenarioId));
        if (Dataset is not ("sphere" or "cylinder" or "cube" or "complex")) throw new ArgumentOutOfRangeException(nameof(Dataset));
        if (Width <= 0 || Height <= 0 || Depth <= 0) throw new ArgumentOutOfRangeException(nameof(Width));
        if (!Spacing.IsFinite || Spacing.X <= 0 || Spacing.Y <= 0 || Spacing.Z <= 0) throw new ArgumentException("Spacing must be finite and positive.", nameof(Spacing));
        if (!double.IsFinite(IsoValue)) throw new ArgumentOutOfRangeException(nameof(IsoValue));
        if (MaximumVoxelBytes <= 0 || MaximumVertices < 0 || MaximumTriangles < 0) throw new ArgumentOutOfRangeException(nameof(MaximumVoxelBytes));
    }
}

public static class GpuMeshScenarioCatalog
{
    private static readonly GpuMeshScenario[] Scenarios =
    [
        new("gpu.small.sphere", "sphere", 48, 48, 48, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.medium.sphere", "sphere", 96, 96, 96, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.large.sphere", "sphere", 160, 160, 160, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.small.cylinder", "cylinder", 48, 48, 48, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.medium.cylinder", "cylinder", 96, 96, 96, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.large.cylinder", "cylinder", 160, 160, 160, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.small.cube", "cube", 48, 48, 48, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.medium.cube", "cube", 96, 96, 96, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.large.cube", "cube", 160, 160, 160, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.small.complex", "complex", 48, 48, 48, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.medium.complex", "complex", 96, 96, 96, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000),
        new("gpu.large.complex", "complex", 160, 160, 160, new(1, 1, 1), 0, 512L * 1024 * 1024, 1_000_000, 2_000_000)
    ];

    public static IReadOnlyList<GpuMeshScenario> All => Scenarios;

    public static GpuMeshScenario Get(string scenarioId) =>
        Scenarios.SingleOrDefault(item => string.Equals(item.ScenarioId, scenarioId, StringComparison.Ordinal))
        ?? throw new ArgumentException($"Unknown GPU mesh scenario '{scenarioId}'.", nameof(scenarioId));
}

public sealed record GpuFrameStatistics(
    int FrameCount,
    double MeasurementDurationMilliseconds,
    double? AverageFramesPerSecond,
    double? MedianFrameTimeMilliseconds,
    double? P95FrameTimeMilliseconds,
    double? P99FrameTimeMilliseconds,
    double? MinimumFrameTimeMilliseconds,
    double? MaximumFrameTimeMilliseconds,
    double? FrameTimeVarianceMillisecondsSquared,
    int LongFrameCount,
    double LongFrameThresholdMilliseconds,
    string PercentileMethod,
    IReadOnlyList<double> FrameTimesMilliseconds)
{
    public static GpuFrameStatistics FromSamples(IEnumerable<double> samples, double measurementDurationMilliseconds, double longFrameThresholdMilliseconds = 50, int? observedFrameCount = null)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (!double.IsFinite(measurementDurationMilliseconds) || measurementDurationMilliseconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(measurementDurationMilliseconds));
        if (!double.IsFinite(longFrameThresholdMilliseconds) || longFrameThresholdMilliseconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(longFrameThresholdMilliseconds));
        double[] frames = samples.ToArray();
        if (frames.Any(frame => !double.IsFinite(frame) || frame <= 0))
            throw new ArgumentException("Frame intervals must be finite and greater than zero milliseconds.", nameof(samples));
        int frameCount = observedFrameCount ?? frames.Length;
        if (frameCount < frames.Length || frameCount < 0) throw new ArgumentOutOfRangeException(nameof(observedFrameCount));
        if (frames.Length == 0)
            return new(frameCount, measurementDurationMilliseconds, frameCount * 1000 / measurementDurationMilliseconds, null, null, null, null, null, null, 0, longFrameThresholdMilliseconds, "nearest-rank", frames);

        double[] ordered = frames.Order().ToArray();
        int middle = ordered.Length / 2;
        double median = (ordered.Length & 1) == 1 ? ordered[middle] : ordered[middle - 1] + (ordered[middle] - ordered[middle - 1]) / 2;
        double mean = frames.Average();
        double variance = frames.Length < 2 ? 0 : frames.Sum(value => Math.Pow(value - mean, 2)) / (frames.Length - 1);
        return new(frameCount, measurementDurationMilliseconds, frameCount * 1000 / measurementDurationMilliseconds,
            median, Percentile(ordered, 0.95), Percentile(ordered, 0.99), ordered[0], ordered[^1], variance,
            frames.Count(frame => frame >= longFrameThresholdMilliseconds), longFrameThresholdMilliseconds, "nearest-rank", frames);
    }

    private static double Percentile(double[] sorted, double percentile) => sorted[Math.Max(0, (int)Math.Ceiling(percentile * sorted.Length) - 1)];
}

public sealed record GpuAdapterMetadata(
    string AdapterName,
    string AdapterIdentifier,
    long? DedicatedVideoMemoryBytes,
    long? SharedSystemMemoryBytes,
    string? DriverVersion,
    string? FeatureLevel,
    string RenderingBackend,
    bool ActiveAdapterVerified,
    string? ConfiguredPreferredAdapter,
    bool? PreferredAdapterMatched);

public sealed record GpuTelemetrySample(
    string Phase,
    DateTimeOffset TimestampUtc,
    string MeasurementSource,
    string Scope,
    string? AdapterName,
    string? DriverVersion,
    int? SamplingIntervalMilliseconds,
    double? GpuUtilizationPercent,
    long? GpuMemoryUsedBytes,
    long? GpuMemoryTotalBytes,
    long? ProcessGpuMemoryBytes,
    string? UnavailableReason);

