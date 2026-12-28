namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Canonical cube corner, edge and face numbering for MC33 lookup-table integration.</summary>
internal static class Mc33CellTopology
{
    // Corner order follows the Lewiner lookup-table convention.
    private static readonly (int X, int Y, int Z)[] Corners =
    [
        (0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0),
        (0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)
    ];

    private static readonly (int A, int B)[] Edges =
    [
        (0, 1), (1, 2), (2, 3), (3, 0),
        (4, 5), (5, 6), (6, 7), (7, 4),
        (0, 4), (1, 5), (2, 6), (3, 7)
    ];

    // Each face is cyclically ordered, allowing consistent bilinear saddle decisions.
    private static readonly int[,] Faces =
    {
        { 0, 1, 2, 3 }, { 4, 5, 6, 7 },
        { 0, 1, 5, 4 }, { 3, 2, 6, 7 },
        { 0, 3, 7, 4 }, { 1, 2, 6, 5 }
    };

    internal static (int X, int Y, int Z) Corner(int index)
    {
        if ((uint)index >= 8) throw new ArgumentOutOfRangeException(nameof(index));
        return Corners[index];
    }

    internal static (int A, int B) Edge(int index)
    {
        if ((uint)index >= 12) throw new ArgumentOutOfRangeException(nameof(index));
        return Edges[index];
    }

    internal static int FaceCorner(int face, int position)
    {
        if ((uint)face >= 6) throw new ArgumentOutOfRangeException(nameof(face));
        if ((uint)position >= 4) throw new ArgumentOutOfRangeException(nameof(position));
        return Faces[face, position];
    }

    internal static (long A, long B) GlobalEdgeKey(int i, int j, int k, int edge, ScalarVolume volume)
    {
        ArgumentNullException.ThrowIfNull(volume);
        var (a, b) = Edge(edge);
        var ca = Corner(a); var cb = Corner(b);
        long ax = (long)i + ca.X, ay = (long)j + ca.Y, az = (long)k + ca.Z;
        long bx = (long)i + cb.X, by = (long)j + cb.Y, bz = (long)k + cb.Z;
        if (ax < 0 || ay < 0 || az < 0 || ax >= volume.Width || ay >= volume.Height || az >= volume.Depth ||
            bx < 0 || by < 0 || bz < 0 || bx >= volume.Width || by >= volume.Height || bz >= volume.Depth)
            throw new ArgumentOutOfRangeException(nameof(i), "Cell edge is outside the volume.");
        long idA = (az * volume.Height + ay) * volume.Width + ax;
        long idB = (bz * volume.Height + by) * volume.Width + bx;
        return idA < idB ? (idA, idB) : (idB, idA);
    }
}
