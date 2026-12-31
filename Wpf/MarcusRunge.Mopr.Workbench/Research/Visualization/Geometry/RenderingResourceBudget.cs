namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;

/// <summary>Limits rendering conversion independently from MC33 extraction using estimated source and rendering-buffer bytes.</summary>
public sealed class RenderingResourceBudget
{
    public const int DefaultMaxVertices = 1_000_000;
    public const int DefaultMaxTriangles = 2_000_000;
    public const long DefaultMaxEstimatedBytes = 256L * 1024 * 1024;
    public const double DefaultMaxPositionErrorMillimetres = 0.001;

    public int MaxVertices { get; }
    public int MaxTriangles { get; }
    public long MaxEstimatedBytes { get; }
    public double MaxPositionErrorMillimetres { get; }

    public RenderingResourceBudget(
        int maxVertices = DefaultMaxVertices,
        int maxTriangles = DefaultMaxTriangles,
        long maxEstimatedBytes = DefaultMaxEstimatedBytes,
        double maxPositionErrorMillimetres = DefaultMaxPositionErrorMillimetres)
    {
        if (maxVertices < 0) throw new ArgumentOutOfRangeException(nameof(maxVertices));
        if (maxTriangles < 0) throw new ArgumentOutOfRangeException(nameof(maxTriangles));
        if (maxEstimatedBytes < 0) throw new ArgumentOutOfRangeException(nameof(maxEstimatedBytes));
        if (!double.IsFinite(maxPositionErrorMillimetres) || maxPositionErrorMillimetres < 0)
            throw new ArgumentOutOfRangeException(nameof(maxPositionErrorMillimetres));
        MaxVertices = maxVertices;
        MaxTriangles = maxTriangles;
        MaxEstimatedBytes = maxEstimatedBytes;
        MaxPositionErrorMillimetres = maxPositionErrorMillimetres;
    }
}
