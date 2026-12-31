using System.Numerics;
using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;

/// <summary>Converts immutable LPS meshes into bounded, center-relative RAS float buffers.</summary>
public sealed class TriangleMeshAdapter(RenderingResourceBudget? budget = null)
{
    private const int CancellationCheckInterval = 4096;
    private const int EstimatedRenderingBufferCopies = 4; // Local buffers, Helix collections, GPU buffers, and one resize-headroom copy.
    private readonly RenderingResourceBudget resourceBudget = budget ?? new RenderingResourceBudget();

    public RenderingMeshData Convert(TriangleMesh mesh, CancellationToken cancellationToken = default)
        => Convert(mesh, cancellationToken, null);

    internal RenderingMeshData Convert(TriangleMesh mesh, CancellationToken cancellationToken, Action<int>? onBoundsVertexProcessed)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        cancellationToken.ThrowIfCancellationRequested();

        int vertexCount = mesh.VertexCount;
        int triangleCount = mesh.TriangleCount;
        if (vertexCount > resourceBudget.MaxVertices) throw new InvalidOperationException("Vertex count exceeds the rendering resource budget.");
        if (triangleCount > resourceBudget.MaxTriangles) throw new InvalidOperationException("Triangle count exceeds the rendering resource budget.");

        long estimatedBytes = EstimateWorkingSetBytes(vertexCount, triangleCount);
        if (estimatedBytes > resourceBudget.MaxEstimatedBytes) throw new InvalidOperationException("Estimated rendering resources exceed the rendering byte budget.");

        if (vertexCount == 0)
            return new RenderingMeshData([], [], [], default, false, default, default, estimatedBytes, 0);

        var sourcePositions = mesh.Positions.Span;
        var minimum = new Vector3D(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        var maximum = new Vector3D(double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity);
        for (int i = 0; i < vertexCount; i++)
        {
            if ((i & (CancellationCheckInterval - 1)) == 0) cancellationToken.ThrowIfCancellationRequested();
            var ras = LpsRasTransform.TransformPoint(sourcePositions[i]);
            minimum = new(Math.Min(minimum.X, ras.X), Math.Min(minimum.Y, ras.Y), Math.Min(minimum.Z, ras.Z));
            maximum = new(Math.Max(maximum.X, ras.X), Math.Max(maximum.Y, ras.Y), Math.Max(maximum.Z, ras.Z));
            if ((i & (CancellationCheckInterval - 1)) == CancellationCheckInterval - 1) onBoundsVertexProcessed?.Invoke(i + 1);
        }

        var origin = new Vector3D(minimum.X * 0.5 + maximum.X * 0.5, minimum.Y * 0.5 + maximum.Y * 0.5, minimum.Z * 0.5 + maximum.Z * 0.5);
        if (!origin.IsFinite) throw new InvalidOperationException("Rendering origin is not finite.");

        var positions = new Vector3[vertexCount];
        var normals = new Vector3[vertexCount];
        double maximumError = 0;
        var sourceNormals = mesh.Normals.Span;
        for (int i = 0; i < vertexCount; i++)
        {
            if ((i & (CancellationCheckInterval - 1)) == 0) cancellationToken.ThrowIfCancellationRequested();
            var ras = LpsRasTransform.TransformPoint(sourcePositions[i]);
            var local = new Vector3D(ras.X - origin.X, ras.Y - origin.Y, ras.Z - origin.Z);
            var position = ToFiniteVector3(local, "Position");
            positions[i] = position;
            var restored = new Vector3D((double)position.X + origin.X, (double)position.Y + origin.Y, (double)position.Z + origin.Z);
            maximumError = Math.Max(maximumError, (restored - ras).Length);

            var normal = LpsRasTransform.TransformNormal(sourceNormals[i]);
            normals[i] = ToFiniteVector3(normal, "Normal");
        }
        if (maximumError > resourceBudget.MaxPositionErrorMillimetres)
            throw new InvalidOperationException($"Float rendering conversion error {maximumError:R} mm exceeds the configured tolerance {resourceBudget.MaxPositionErrorMillimetres:R} mm.");

        var triangleIndices = new int[checked(triangleCount * 3)];
        var sourceIndices = mesh.TriangleIndices.Span;
        for (int i = 0; i < sourceIndices.Length; i++)
        {
            if ((i & (CancellationCheckInterval - 1)) == 0) cancellationToken.ThrowIfCancellationRequested();
            triangleIndices[i] = sourceIndices[i];
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new RenderingMeshData(positions, normals, triangleIndices, origin, true, minimum, maximum, estimatedBytes, maximumError);
    }

    internal static long EstimateWorkingSetBytes(long vertexCount, long triangleCount)
    {
        if (vertexCount < 0) throw new ArgumentOutOfRangeException(nameof(vertexCount));
        if (triangleCount < 0) throw new ArgumentOutOfRangeException(nameof(triangleCount));

        try
        {
            long indexCount = checked(triangleCount * 3);
            long sourceMeshBytes = checked(vertexCount * sizeof(double) * 6 + indexCount * sizeof(int));
            long renderingBufferBytes = checked(vertexCount * sizeof(float) * 6 + indexCount * sizeof(int));
            return checked(sourceMeshBytes + renderingBufferBytes * EstimatedRenderingBufferCopies);
        }
        catch (OverflowException exception)
        {
            throw new InvalidOperationException("Rendering working-set size calculation overflowed.", exception);
        }
    }

    private static Vector3 ToFiniteVector3(Vector3D value, string component)
    {
        var result = new Vector3((float)value.X, (float)value.Y, (float)value.Z);
        if (!float.IsFinite(result.X) || !float.IsFinite(result.Y) || !float.IsFinite(result.Z))
            throw new InvalidOperationException($"{component} cannot be represented as finite single-precision coordinates.");
        return result;
    }
}
