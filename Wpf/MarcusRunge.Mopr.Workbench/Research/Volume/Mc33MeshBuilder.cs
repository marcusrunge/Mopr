namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Deterministic, resource-bounded assembly of MC33 tiling triangles in DICOM-LPS millimetres.</summary>
internal sealed class Mc33MeshBuilder
{
    private readonly ScalarVolume volume;
    private readonly double isoValue;
    private readonly MeshResourceBudget budget;
    private readonly List<Vector3D> positions = [];
    private readonly List<Vector3D> accumulatedNormals = [];
    private readonly List<int> indices = [];
    private readonly Dictionary<(long A, long B), int> sharedEdges = [];

    internal Mc33MeshBuilder(ScalarVolume volume, double isoValue, MeshResourceBudget budget)
    {
        this.volume = volume ?? throw new ArgumentNullException(nameof(volume));
        if (!double.IsFinite(isoValue)) throw new ArgumentOutOfRangeException(nameof(isoValue));
        this.budget = budget ?? throw new ArgumentNullException(nameof(budget));
        this.isoValue = isoValue;
    }

    /// <summary>Adds one triangle. Edge 12 identifies the optional vertex inside the current cell.</summary>
    internal void AddTriangle(int i, int j, int k, int a, int b, int c, Vector3D? interior = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if ((uint)a > 12 || (uint)b > 12 || (uint)c > 12) throw new ArgumentOutOfRangeException(nameof(a));
        if ((a == 12 || b == 12 || c == 12) && (!interior.HasValue || !interior.Value.IsFinite))
            throw new ArgumentException("A finite interior vertex is required for edge 12.", nameof(interior));
        if (a == b || b == c || a == c) return;

        Span<int> edges = stackalloc int[3] { a, b, c };
        Span<Vector3D> points = stackalloc Vector3D[3];
        Span<int> resolved = stackalloc int[3];
        Span<(long A, long B)> keys = stackalloc (long A, long B)[3];
        int pending = 0;

        for (int n = 0; n < 3; n++)
        {
            int edge = edges[n];
            points[n] = edge == 12 ? interior!.Value : Mc33EdgeInterpolation.Interpolate(volume, i, j, k, edge, isoValue);
            keys[n] = edge == 12
                ? (-1L, ((long)k * volume.Height + j) * volume.Width + i)
                : Mc33CellTopology.GlobalEdgeKey(i, j, k, edge, volume);
        }

        var normal = (points[1] - points[0]).Cross(points[2] - points[0]);
        if (!normal.IsFinite || !double.IsFinite(normal.Length) || normal.Length <= 1e-12) return;

        // Resolve and budget the entire triangle before mutating any mesh collection.
        for (int n = 0; n < 3; n++)
        {
            if (sharedEdges.TryGetValue(keys[n], out int existing))
            {
                resolved[n] = existing;
                continue;
            }

            // A new key may already have been reserved by another corner of this triangle.
            int previous = -1;
            for (int m = 0; m < n; m++)
            {
                if (keys[m] == keys[n]) { previous = m; break; }
            }
            resolved[n] = previous >= 0 ? resolved[previous] : checked(positions.Count + pending++);
        }
        if (resolved[0] == resolved[1] || resolved[1] == resolved[2] || resolved[0] == resolved[2]) return;
        if ((long)indices.Count / 3 >= budget.MaxTriangles) throw new MeshBudgetExceededException("MC33 triangle budget exceeded.");
        if ((long)positions.Count + pending > budget.MaxVertices) throw new MeshBudgetExceededException("MC33 vertex budget exceeded.");
        if ((long)indices.Count + 3 > Array.MaxLength) throw new MeshBudgetExceededException("MC33 triangle index array limit exceeded.");

        cancellationToken.ThrowIfCancellationRequested();
        for (int n = 0; n < 3; n++)
        {
            if (resolved[n] < positions.Count || sharedEdges.ContainsKey(keys[n])) continue;
            positions.Add(points[n]);
            accumulatedNormals.Add(new(0, 0, 0));
            sharedEdges.Add(keys[n], resolved[n]);
        }
        indices.Add(resolved[0]); indices.Add(resolved[1]); indices.Add(resolved[2]);
        for (int n = 0; n < 3; n++) accumulatedNormals[resolved[n]] += normal;
    }

    internal TriangleMesh Build(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normals = new Vector3D[accumulatedNormals.Count];
        for (int i = 0; i < normals.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!accumulatedNormals[i].IsFinite || !double.IsFinite(accumulatedNormals[i].Length) || accumulatedNormals[i].Length <= 0)
                throw new InvalidOperationException("MC33 mesh contains an invalid accumulated normal.");
            normals[i] = accumulatedNormals[i].Unit();
        }
        return new TriangleMesh(positions, indices, normals, budget);
    }
}
