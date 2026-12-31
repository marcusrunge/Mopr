using HelixToolkit.SharpDX;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Rendering;

/// <summary>Creates the installed HelixToolkit geometry from prepared local RAS buffers.</summary>
public static class HelixMeshAdapter
{
    private const int CancellationCheckInterval = 4096;

    public static MeshGeometry3D CreateGeometry(RenderingMeshData data, CancellationToken cancellationToken = default)
        => CreateGeometry(data, cancellationToken, null);

    internal static MeshGeometry3D CreateGeometry(RenderingMeshData data, CancellationToken cancellationToken,
        Action<int>? onPositionsProcessed)
    {
        ArgumentNullException.ThrowIfNull(data);
        cancellationToken.ThrowIfCancellationRequested();
        var geometry = new MeshGeometry3D
        {
            Positions = new(),
            Normals = new(),
            TriangleIndices = new()
        };
        try
        {
            var positions = data.Positions.Span;
            for (int i = 0; i < positions.Length; i++)
            {
                if ((i & (CancellationCheckInterval - 1)) == 0) cancellationToken.ThrowIfCancellationRequested();
                geometry.Positions.Add(positions[i]);
                if ((i & (CancellationCheckInterval - 1)) == CancellationCheckInterval - 1) onPositionsProcessed?.Invoke(i + 1);
            }

            var normals = data.Normals.Span;
            for (int i = 0; i < normals.Length; i++)
            {
                if ((i & (CancellationCheckInterval - 1)) == 0) cancellationToken.ThrowIfCancellationRequested();
                geometry.Normals.Add(normals[i]);
            }

            var indices = data.TriangleIndices.Span;
            for (int i = 0; i < indices.Length; i++)
            {
                if ((i & (CancellationCheckInterval - 1)) == 0) cancellationToken.ThrowIfCancellationRequested();
                geometry.TriangleIndices.Add(indices[i]);
            }

            if (data.VertexCount > 0) geometry.UpdateBounds();
            cancellationToken.ThrowIfCancellationRequested();
            if (data.VertexCount > 0) geometry.SetAsTransient();
            return geometry;
        }
        catch
        {
            geometry.ClearAllGeometryData();
            throw;
        }
    }
}
