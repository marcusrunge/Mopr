using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Rendering;
using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;

internal sealed record GpuSourceMesh(GpuMeshScenario Scenario, TriangleMesh Mesh, string Fingerprint,
    double SyntheticFieldGenerationMilliseconds, double Mc33ExtractionMilliseconds);

internal sealed record GpuPreparedMesh(
    GpuMeshScenario Scenario,
    TriangleMesh Mesh,
    RenderingMeshData RenderingData,
    HelixToolkit.SharpDX.MeshGeometry3D Geometry,
    string Fingerprint,
    double SyntheticFieldGenerationMilliseconds,
    double Mc33ExtractionMilliseconds,
    double TriangleMeshConversionMilliseconds,
    double HelixGeometryPreparationMilliseconds);

internal static class GpuMeshFactory
{
    public static Task<GpuPreparedMesh> CreateAsync(GpuMeshScenario scenario, CancellationToken cancellationToken) =>
        Task.Run(() => Create(scenario, cancellationToken), cancellationToken);

    private static GpuPreparedMesh Create(GpuMeshScenario scenario, CancellationToken cancellationToken)
    {
        GpuSourceMesh source = CreateSource(scenario, cancellationToken);
        var mesh = source.Mesh;
        string fingerprint = source.Fingerprint;
        var conversionTimer = System.Diagnostics.Stopwatch.StartNew();
        var renderingData = new TriangleMeshAdapter(new RenderingResourceBudget(
            RenderingResourceBudget.DefaultMaxVertices,
            RenderingResourceBudget.DefaultMaxTriangles,
            RenderingResourceBudget.DefaultMaxEstimatedBytes,
            RenderingResourceBudget.DefaultMaxPositionErrorMillimetres)).Convert(mesh, cancellationToken);
        conversionTimer.Stop();

        var helixTimer = System.Diagnostics.Stopwatch.StartNew();
        var helixGeometry = HelixMeshAdapter.CreateGeometry(renderingData, cancellationToken);
        helixTimer.Stop();
        return new(scenario, mesh, renderingData, helixGeometry, fingerprint, source.SyntheticFieldGenerationMilliseconds,
            source.Mc33ExtractionMilliseconds, conversionTimer.Elapsed.TotalMilliseconds, helixTimer.Elapsed.TotalMilliseconds);
    }

    public static Task<GpuSourceMesh> CreateSourceMeshAsync(GpuMeshScenario scenario, CancellationToken cancellationToken) =>
        Task.Run(() => CreateSource(scenario, cancellationToken), cancellationToken);

    private static GpuSourceMesh CreateSource(GpuMeshScenario scenario, CancellationToken cancellationToken)
    {
        scenario.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        var volumeGeometry = new VolumeGeometry(new(0, 0, 0), scenario.Spacing, VolumeOrientation.Identity);
        var volume = new ScalarVolume(scenario.Width, scenario.Height, scenario.Depth, volumeGeometry);
        if (checked(volume.Length * sizeof(short)) > scenario.MaximumVoxelBytes)
            throw new InvalidOperationException("Synthetic source volume exceeds the configured voxel memory budget.");
        Vector3D centre = volumeGeometry.ToPatient(new((scenario.Width - 1) / 2d, (scenario.Height - 1) / 2d, (scenario.Depth - 1) / 2d));
        double radius = Math.Min(scenario.Width * scenario.Spacing.X, Math.Min(scenario.Height * scenario.Spacing.Y, scenario.Depth * scenario.Spacing.Z)) / 4;
        var fieldTimer = System.Diagnostics.Stopwatch.StartNew();
        switch (scenario.Dataset)
        {
            case "sphere": SyntheticVolumes.Sphere(volume, centre, radius, 100, -100); break;
            case "cube": SyntheticVolumes.Cube(volume, centre, radius * 2, 100, -100); break;
            case "cylinder": SyntheticVolumes.Cylinder(volume, centre, radius, radius * 2, new(0, 0, 1), 100, -100); break;
            case "complex": FillComplexField(volume, cancellationToken); break;
            default: throw new ArgumentOutOfRangeException(nameof(scenario));
        }
        fieldTimer.Stop();
        var extractionTimer = System.Diagnostics.Stopwatch.StartNew();
        var mesh = MarchingCubesExtractor.Extract(volume, scenario.IsoValue,
            new MeshResourceBudget(scenario.MaximumVertices, scenario.MaximumTriangles), cancellationToken);
        extractionTimer.Stop();
        cancellationToken.ThrowIfCancellationRequested();
        return new(scenario, mesh, DeterministicFingerprints.ForMesh(mesh), fieldTimer.Elapsed.TotalMilliseconds,
            extractionTimer.Elapsed.TotalMilliseconds);
    }

    private static void FillComplexField(ScalarVolume volume, CancellationToken cancellationToken)
    {
        for (int z = 0; z < volume.Depth; z++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (int y = 0; y < volume.Height; y++)
            for (int x = 0; x < volume.Width; x++)
            {
                double value = 35 * Math.Sin(x * 0.17) + 30 * Math.Cos(y * 0.13) + 25 * Math.Sin(z * 0.11) + 10 * Math.Sin((x + y + z) * 0.07);
                volume[x, y, z] = (short)Math.Round(value, MidpointRounding.ToEven);
            }
        }
    }
}
