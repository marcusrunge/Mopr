using System.Numerics;
using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;

/// <summary>Rendering-local float buffers plus their exact RAS origin and physical bounds.</summary>
public sealed class RenderingMeshData
{
    private readonly Vector3[] positions;
    private readonly Vector3[] normals;
    private readonly int[] triangleIndices;

    public int VertexCount => positions.Length;
    public int TriangleCount => triangleIndices.Length / 3;
    public ReadOnlyMemory<Vector3> Positions => positions;
    public ReadOnlyMemory<Vector3> Normals => normals;
    public ReadOnlyMemory<int> TriangleIndices => triangleIndices;
    public Vector3D RenderingOrigin { get; }
    public bool HasBounds { get; }
    public Vector3D BoundsMinimum { get; }
    public Vector3D BoundsMaximum { get; }
    public Vector3D BoundsSize => HasBounds ? BoundsMaximum - BoundsMinimum : default;
    /// <summary>Estimated peak bytes for source arrays and four rendering-buffer copies; not measured GPU memory.</summary>
    public long EstimatedBufferBytes { get; }
    public double MaximumPositionErrorMillimetres { get; }

    internal RenderingMeshData(Vector3[] positions, Vector3[] normals, int[] triangleIndices, Vector3D renderingOrigin,
        bool hasBounds, Vector3D boundsMinimum, Vector3D boundsMaximum, long estimatedBufferBytes, double maximumPositionErrorMillimetres)
    {
        this.positions = positions;
        this.normals = normals;
        this.triangleIndices = triangleIndices;
        RenderingOrigin = renderingOrigin;
        HasBounds = hasBounds;
        BoundsMinimum = boundsMinimum;
        BoundsMaximum = boundsMaximum;
        EstimatedBufferBytes = estimatedBufferBytes;
        MaximumPositionErrorMillimetres = maximumPositionErrorMillimetres;
    }
}
