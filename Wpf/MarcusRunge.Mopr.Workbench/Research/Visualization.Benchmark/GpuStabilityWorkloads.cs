using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Rendering;
using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;

internal static class GpuStabilityWorkloads
{
    public static bool IsCpuScenario(string scenarioId) =>
        new[] { "mesh-conversion", "helix-geometry", "combined-cpu" }.Any(operation =>
            new[] { "small", "medium", "large" }.Any(size => scenarioId == $"mopr.f7.stability.{operation}.{size}"));

    public static GpuMeshScenario GetCpuMesh(string scenarioId)
    {
        string size = scenarioId.EndsWith(".small", StringComparison.Ordinal) ? "small" :
            scenarioId.EndsWith(".medium", StringComparison.Ordinal) ? "medium" :
            scenarioId.EndsWith(".large", StringComparison.Ordinal) ? "large" :
            throw new ArgumentException($"Unknown CPU mesh stability scenario '{scenarioId}'.", nameof(scenarioId));
        return GpuMeshScenarioCatalog.Get($"gpu.{size}.sphere");
    }

    public static BenchmarkScenario CreateScenario(GpuMeshScenario mesh, string scenarioId) => new(
        scenarioId, BenchmarkWorkloadKind.Mc33Extraction, $"stability/{mesh.Dataset}",
        mesh.Width, mesh.Height, mesh.Depth, mesh.Spacing, new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(0, 0, 1),
        Operation(scenarioId) switch
        {
            "mesh-conversion" => "TriangleMeshAdapter.Convert",
            "helix-geometry" => "HelixMeshAdapter.CreateGeometry",
            _ => "Synthetic volume + MC33 + TriangleMeshAdapter.Convert + HelixMeshAdapter.CreateGeometry"
        },
        IsoValue: mesh.IsoValue, WarmupIterations: 0, MeasuredIterations: 1,
        MaximumVoxelBytes: mesh.MaximumVoxelBytes, MaximumVertices: mesh.MaximumVertices, MaximumTriangles: mesh.MaximumTriangles);

    public static async ValueTask<BenchmarkSession> SetupCpuAsync(string scenarioId, GpuMeshScenario mesh, CancellationToken cancellationToken)
    {
        switch (Operation(scenarioId))
        {
            case "mesh-conversion":
            {
                GpuSourceMesh? source = await GpuMeshFactory.CreateSourceMeshAsync(mesh, cancellationToken).ConfigureAwait(false);
                return new BenchmarkSession(token =>
                {
                    token.ThrowIfCancellationRequested();
                    var currentSource = source ?? throw new InvalidOperationException("Source mesh was released before conversion.");
                    var data = new TriangleMeshAdapter().Convert(currentSource.Mesh, token);
                    return ValueTask.FromResult<BenchmarkOutput?>(Output(currentSource, data.VertexCount, data.TriangleCount, data.EstimatedBufferBytes));
                }, () =>
                {
                    source = null;
                    return ValueTask.CompletedTask;
                });
            }
            case "helix-geometry":
            {
                GpuSourceMesh? source = await GpuMeshFactory.CreateSourceMeshAsync(mesh, cancellationToken).ConfigureAwait(false);
                RenderingMeshData? data = new TriangleMeshAdapter().Convert(source.Mesh, cancellationToken);
                return new BenchmarkSession(token =>
                {
                    token.ThrowIfCancellationRequested();
                    var currentSource = source ?? throw new InvalidOperationException("Source mesh was released before geometry preparation.");
                    var currentData = data ?? throw new InvalidOperationException("Rendering mesh data was released before geometry preparation.");
                    var geometry = HelixMeshAdapter.CreateGeometry(currentData, token);
                    var positions = geometry.Positions ?? throw new InvalidOperationException("Helix geometry returned no positions.");
                    var triangleIndices = geometry.TriangleIndices ?? throw new InvalidOperationException("Helix geometry returned no triangle indices.");
                    return ValueTask.FromResult<BenchmarkOutput?>(Output(currentSource, positions.Count,
                        triangleIndices.Count / 3, currentData.EstimatedBufferBytes));
                }, () =>
                {
                    source = null;
                    data = null;
                    return ValueTask.CompletedTask;
                });
            }
            case "combined-cpu":
            {
                GpuPreparedMesh? prepared = null;
                return new BenchmarkSession(async token =>
                {
                    prepared = await GpuMeshFactory.CreateAsync(mesh, token).ConfigureAwait(false);
                    return Output(prepared, prepared.Mesh.VertexCount, prepared.Mesh.TriangleCount, prepared.RenderingData.EstimatedBufferBytes);
                }, () =>
                {
                    prepared = null;
                    return ValueTask.CompletedTask;
                });
            }
            default:
                throw new ArgumentException($"Unsupported CPU stability scenario '{scenarioId}'.", nameof(scenarioId));
        }
    }

    private static string Operation(string scenarioId)
    {
        if (!IsCpuScenario(scenarioId)) throw new ArgumentException($"Unknown CPU stability scenario '{scenarioId}'.", nameof(scenarioId));
        return scenarioId.Split('.')[3];
    }

    private static BenchmarkOutput Output(GpuSourceMesh source, int vertexCount, int triangleCount, long estimatedBytes) =>
        new(null, null, vertexCount, triangleCount, estimatedBytes,
            FingerprintAlgorithm: "sha256-little-endian-v1", ContentFingerprint: source.Fingerprint, ValidationPassed: true);

    private static BenchmarkOutput Output(GpuPreparedMesh prepared, int vertexCount, int triangleCount, long estimatedBytes) =>
        new(null, null, vertexCount, triangleCount, estimatedBytes,
            FingerprintAlgorithm: "sha256-little-endian-v1", ContentFingerprint: prepared.Fingerprint, ValidationPassed: true);
}
