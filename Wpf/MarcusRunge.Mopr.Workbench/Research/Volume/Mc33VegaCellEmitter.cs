namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Feeds corrected Vega MC33 cell patterns into the existing resource-bounded MOPR mesh builder.</summary>
internal static class Mc33VegaCellEmitter
{
    internal static void Emit(ScalarVolume volume, Mc33MeshBuilder builder, int x, int y, int z, double isoValue, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(volume);
        ArgumentNullException.ThrowIfNull(builder);
        cancellationToken.ThrowIfCancellationRequested();
        Span<short> corners = stackalloc short[8];
        for (int corner = 0; corner < 8; corner++)
        {
            var (dx, dy, dz) = Mc33CellTopology.Corner(corner);
            corners[corner] = volume[x + dx, y + dy, z + dz];
        }

        int[] edges = Mc33VegaTopologyAdapter.SelectMoprEdges(corners, isoValue);
        if (edges.Length == 0) return;
        if (edges.Length % 3 != 0) throw new InvalidOperationException("The MC33 cell pattern is incomplete.");

        // Vega's interior vertex is the physical center of the current voxel cell.
        Vector3D? center = Array.IndexOf(edges, 12) >= 0 ? volume.Geometry.ToPatient(new Vector3D(x + 0.5, y + 0.5, z + 0.5)) : null;
        for (int i = 0; i < edges.Length; i += 3)
        {
            cancellationToken.ThrowIfCancellationRequested();
            builder.AddTriangle(x, y, z, edges[i], edges[i + 1], edges[i + 2], center, cancellationToken);
        }
    }
}
