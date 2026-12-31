using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public sealed record StabilityScenarioDefinition(string ScenarioId, BenchmarkScenario BenchmarkScenario, string Operation);

public static class StabilityScenarioCatalog
{
    private static readonly IReadOnlyList<BenchmarkScenario> CpuScenarios = BenchmarkScenarioCatalog.Create();
    private static readonly StabilityScenarioDefinition[] Scenarios = CreateScenarios();

    public static IReadOnlyList<StabilityScenarioDefinition> Cpu => Scenarios;

    public static StabilityScenarioDefinition GetCpu(string scenarioId) => Scenarios.SingleOrDefault(item => item.ScenarioId == scenarioId)
        ?? throw new ArgumentException($"Unknown CPU stability scenario '{scenarioId}'.", nameof(scenarioId));

    private static StabilityScenarioDefinition[] CreateScenarios()
    {
        var definitions = new List<StabilityScenarioDefinition>();
        foreach (var size in new[] { (Name: "small", Dimension: 128), (Name: "medium", Dimension: 256), (Name: "large", Dimension: 512) })
        {
            definitions.Add(SyntheticDefinition(size.Name, size.Dimension));
            definitions.Add(WorkloadDefinition($"dicom.{size.Name}", BenchmarkWorkloadKind.DicomReconstruction, size.Dimension));
            definitions.Add(WorkloadDefinition($"mpr.{size.Name}", BenchmarkWorkloadKind.MprReconstruction, size.Dimension));
            definitions.Add(WorkloadDefinition($"mc33.{size.Name}", BenchmarkWorkloadKind.Mc33Extraction, size.Dimension));
        }
        return [.. definitions];
    }

    private static StabilityScenarioDefinition SyntheticDefinition(string size, int dimension)
    {
        var source = CpuScenarios.Single(item => item.Workload == BenchmarkWorkloadKind.Mc33Extraction && item.Width == dimension && item.Dataset.Contains("sphere", StringComparison.Ordinal) && item.IsoValue == 0);
        var scenario = source with
        {
            ScenarioId = $"mopr.f7.stability.synthetic-volume.{size}",
            Dataset = $"{size}-deterministic-sphere",
            Algorithm = "ScalarVolume allocation + SyntheticVolumes.Sphere",
            WarmupIterations = 0,
            MeasuredIterations = 1
        };
        return new(scenario.ScenarioId, scenario, "synthetic-volume");
    }

    private static StabilityScenarioDefinition WorkloadDefinition(string id, BenchmarkWorkloadKind workload, int dimension)
    {
        BenchmarkScenario source = CpuScenarios.First(item => item.Workload == workload && item.Width == dimension);
        var scenario = source with { ScenarioId = $"mopr.f7.stability.{id}", WarmupIterations = 0, MeasuredIterations = 1 };
        return new(scenario.ScenarioId, scenario, workload switch
        {
            BenchmarkWorkloadKind.DicomReconstruction => "DicomVolumeReconstructor.Reconstruct",
            BenchmarkWorkloadKind.MprReconstruction => "MprReconstructor.Nearest",
            BenchmarkWorkloadKind.Mc33Extraction => "MarchingCubesExtractor.Extract",
            _ => throw new ArgumentOutOfRangeException(nameof(workload))
        });
    }
}

internal static class StabilityWorkloads
{
    public static ValueTask<BenchmarkSession> SetupAsync(StabilityScenarioDefinition definition, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (definition.Operation != "synthetic-volume") return BenchmarkWorkloads.SetupAsync(definition.BenchmarkScenario, cancellationToken);

        ScalarVolume? volume = null;
        return ValueTask.FromResult(new BenchmarkSession(token =>
        {
            token.ThrowIfCancellationRequested();
            volume = new ScalarVolume(definition.BenchmarkScenario.Width, definition.BenchmarkScenario.Height,
                definition.BenchmarkScenario.Depth, new VolumeGeometry(definition.BenchmarkScenario.Origin, definition.BenchmarkScenario.Spacing,
                    new VolumeOrientation(definition.BenchmarkScenario.OrientationX, definition.BenchmarkScenario.OrientationY, definition.BenchmarkScenario.OrientationZ)));
            Vector3D centre = volume.Geometry.ToPatient(new((volume.Width - 1) / 2d, (volume.Height - 1) / 2d, (volume.Depth - 1) / 2d));
            double radius = Math.Min(volume.Width * definition.BenchmarkScenario.Spacing.X,
                Math.Min(volume.Height * definition.BenchmarkScenario.Spacing.Y, volume.Depth * definition.BenchmarkScenario.Spacing.Z)) / 4;
            SyntheticVolumes.Sphere(volume, centre, radius, 100, -100);
            string fingerprint = DeterministicFingerprints.ForVolume(volume);
            return ValueTask.FromResult<BenchmarkOutput?>(new(volume.Width, volume.Height, VoxelCount: volume.Length,
                FingerprintAlgorithm: "sha256-little-endian-v1", ContentFingerprint: fingerprint, ValidationPassed: true));
        }, () =>
        {
            volume = null;
            return ValueTask.CompletedTask;
        }));
    }
}
