namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Extracts a physical DICOM-LPS isosurface using the corrected Vega MC33 cell selection.</summary>
public static class MarchingCubesExtractor
{
    /// <summary>Extracts a triangle mesh with shared edge vertices, bounded resources and cancellation.</summary>
    public static TriangleMesh Extract(ScalarVolume volume, double isoValue, MeshResourceBudget? budget = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(volume);
        if (!double.IsFinite(isoValue)) throw new ArgumentOutOfRangeException(nameof(isoValue));
        cancellationToken.ThrowIfCancellationRequested();

        var builder = new Mc33MeshBuilder(volume, isoValue, budget ?? new MeshResourceBudget());
        for (int z = 0; z < volume.Depth - 1; z++)
        for (int y = 0; y < volume.Height - 1; y++)
        for (int x = 0; x < volume.Width - 1; x++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Mc33VegaCellEmitter.Emit(volume, builder, x, y, z, isoValue, cancellationToken);
        }

        return builder.Build(cancellationToken);
    }
}
