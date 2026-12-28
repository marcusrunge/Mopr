namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Deterministic isosurface extraction using a consistent six-tetrahedra decomposition of every cube.</summary>
/// <remarks>The shared body diagonal (0, 6) fixes face triangulation across neighboring cells and avoids ambiguous cube cases.</remarks>
public static class MarchingCubesExtractor
{
    private static readonly (int X, int Y, int Z)[] Corners =
    [
        (0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0),
        (0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)
    ];

    private static readonly int[,] Tetrahedra =
    {
        { 0, 5, 1, 6 }, { 0, 1, 2, 6 }, { 0, 2, 3, 6 },
        { 0, 3, 7, 6 }, { 0, 7, 4, 6 }, { 0, 4, 5, 6 }
    };

    private readonly record struct Corner(long Id, Vector3D Voxel, short Value);
    private readonly record struct Crossing(long A, long B, Vector3D Patient);

    public static TriangleMesh Extract(ScalarVolume volume, double isoValue, MeshResourceBudget? budget = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(volume);
        if (!double.IsFinite(isoValue)) throw new ArgumentOutOfRangeException(nameof(isoValue));
        budget ??= new MeshResourceBudget();
        cancellationToken.ThrowIfCancellationRequested();

        var positions = new List<Vector3D>();
        var indices = new List<int>();
        var faceNormals = new List<Vector3D>();
        var cache = new Dictionary<(long A, long B), int>();
        var corners = new Corner[8];
        Span<int> inside = stackalloc int[4];
        Span<int> outside = stackalloc int[4];

        // The cache stores only edges that contribute to emitted triangles; its size is bounded by MaxVertices.
        for (int k = 0; k < volume.Depth - 1; k++)
        for (int j = 0; j < volume.Height - 1; j++)
        for (int i = 0; i < volume.Width - 1; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (int c = 0; c < 8; c++)
            {
                var (dx, dy, dz) = Corners[c];
                int x = i + dx, y = j + dy, z = k + dz;
                corners[c] = new Corner(((long)z * volume.Height + y) * volume.Width + x, new(x, y, z), volume[x, y, z]);
            }

            for (int t = 0; t < Tetrahedra.GetLength(0); t++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int ni = 0, no = 0;
                for (int v = 0; v < 4; v++)
                {
                    int c = Tetrahedra[t, v];
                    if (corners[c].Value > isoValue) inside[ni++] = c;
                    else outside[no++] = c;
                }
                if (ni == 0 || no == 0) continue;

                // Higher scalar values define the interior; orient all faces toward lower values.
                Vector3D high = new(0, 0, 0), low = new(0, 0, 0);
                for (int n = 0; n < ni; n++) high += corners[inside[n]].Voxel;
                for (int n = 0; n < no; n++) low += corners[outside[n]].Voxel;
                Vector3D outward = volume.Geometry.ToPatient(low * (1.0 / no)) - volume.Geometry.ToPatient(high * (1.0 / ni));

                Crossing Cross(int a, int b)
                {
                    var ca = corners[a]; var cb = corners[b];
                    double denominator = (double)cb.Value - ca.Value;
                    if (denominator == 0) throw new InvalidOperationException("A crossing must have different endpoint values.");
                    double fraction = (isoValue - ca.Value) / denominator;
                    fraction = Math.Clamp(fraction, 0, 1);
                    Vector3D voxel = ca.Voxel + fraction * (cb.Voxel - ca.Voxel);
                    return new(ca.Id, cb.Id, volume.Geometry.ToPatient(voxel));
                }

                void Emit(Crossing a, Crossing b, Crossing c)
                {
                    var normal = (b.Patient - a.Patient).Cross(c.Patient - a.Patient);
                    if (!normal.IsFinite || !double.IsFinite(normal.Length) || normal.Length <= 1e-12) return;
                    if (normal.Dot(outward) < 0) (b, c) = (c, b);
                    if ((long)indices.Count / 3 >= budget.MaxTriangles) throw new MeshBudgetExceededException("Triangle budget exceeded during extraction.");

                    int GetIndex(Crossing crossing)
                    {
                        var key = crossing.A < crossing.B ? (crossing.A, crossing.B) : (crossing.B, crossing.A);
                        if (cache.TryGetValue(key, out int existing)) return existing;
                        if (positions.Count >= budget.MaxVertices) throw new MeshBudgetExceededException("Vertex budget exceeded during extraction.");
                        int index = positions.Count;
                        positions.Add(crossing.Patient);
                        faceNormals.Add(new(0, 0, 0));
                        cache.Add(key, index);
                        return index;
                    }

                    int ia = GetIndex(a), ib = GetIndex(b), ic = GetIndex(c);
                    if (ia == ib || ib == ic || ia == ic) return;
                    indices.Add(ia); indices.Add(ib); indices.Add(ic);
                    var face = (positions[ib] - positions[ia]).Cross(positions[ic] - positions[ia]);
                    faceNormals[ia] += face; faceNormals[ib] += face; faceNormals[ic] += face;
                }

                if (ni == 1)
                    Emit(Cross(inside[0], outside[0]), Cross(inside[0], outside[1]), Cross(inside[0], outside[2]));
                else if (ni == 3)
                    Emit(Cross(outside[0], inside[0]), Cross(outside[0], inside[1]), Cross(outside[0], inside[2]));
                else
                {
                    var ac = Cross(inside[0], outside[0]); var ad = Cross(inside[0], outside[1]);
                    var bc = Cross(inside[1], outside[0]); var bd = Cross(inside[1], outside[1]);
                    Emit(ac, ad, bc);
                    Emit(ad, bd, bc);
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        for (int i = 0; i < faceNormals.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!faceNormals[i].IsFinite || faceNormals[i].Length <= 0) throw new InvalidOperationException("A vertex has no valid surface normal.");
            faceNormals[i] = faceNormals[i].Unit();
        }
        return new TriangleMesh(positions, indices, faceNormals, budget);
    }
}
