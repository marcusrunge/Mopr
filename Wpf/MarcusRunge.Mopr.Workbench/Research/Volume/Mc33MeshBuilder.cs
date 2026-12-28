namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Budgeted, deterministic triangle assembly for MC33 tilings.</summary>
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

    /// <summary>Adds a tiling triangle; edge index 12 denotes the optional cell-internal vertex.</summary>
    internal void AddTriangle(int i, int j, int k, int a, int b, int c, Vector3D? interior = null)
    {
        if ((uint)a > 12 || (uint)b > 12 || (uint)c > 12) throw new ArgumentOutOfRangeException(nameof(a));
        if ((a == 12 || b == 12 || c == 12) && (!interior.HasValue || !interior.Value.IsFinite))
            throw new ArgumentException("The interior vertex must be finite when edge 12 is referenced.", nameof(interior));

        Vector3D Position(int edge) => edge == 12 ? interior!.Value : Mc33EdgeInterpolation.Interpolate(volume, i, j, k, edge, isoValue);
        var pa = Position(a); var pb = Position(b); var pc = Position(c);
        var normal = (pb - pa).Cross(pc - pa);
        if (!normal.IsFinite || !double.IsFinite(normal.Length) || normal.Length <= 1e-12) return;
        if ((long)indices.Count / 3 >= budget.MaxTriangles) throw new MeshBudgetExceededException("MC33 triangle budget exceeded.");

        int GetIndex(int edge, Vector3D position)
        {
            if (edge != 12)
            {
                var key = Mc33CellTopology.GlobalEdgeKey(i, j, k, edge, volume);
                if (sharedEdges.TryGetValue(key, out int cached)) return cached;
                if (positions.Count >= budget.MaxVertices) throw new MeshBudgetExceededException("MC33 vertex budget exceeded.");
                int index = positions.Count;
                positions.Add(position);
                accumulatedNormals.Add(new(0, 0, 0));
                sharedEdges.Add(key, index);
                return index;
            }

            // The interior point is local to one cube; reuse it within that cube.
            var interiorKey = ((long)k * volume.Height + j) * volume.Width + i;
            var keyForCell = (-1L, interiorKey);
            if (sharedEdges.TryGetValue(keyForCell, out int existing)) return existing;
            if (positions.Count >= budget.MaxVertices) throw new MeshBudgetExceededException("MC33 vertex budget exceeded.");
            int created = positions.Count;
            positions.Add(position);
            accumulatedNormals.Add(new(0, 0, 0));
            sharedEdges.Add(keyForCell, created);
            return created;
        }

        int ia = GetIndex(a, pa), ib = GetIndex(b, pb), ic = GetIndex(c, pc);
        if (ia == ib || ib == ic || ia == ic) return;
        indices.Add(ia); indices.Add(ib); indices.Add(ic);
        accumulatedNormals[ia] += normal;
        accumulatedNormals[ib] += normal;
        accumulatedNormals[ic] += normal;
    }

    internal TriangleMesh Build(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normals = new Vector3D[accumulatedNormals.Count];
        for (int i = 0; i < normals.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!accumulatedNormals[i].IsFinite || accumulatedNormals[i].Length <= 0)
                throw new InvalidOperationException("MC33 mesh contains an invalid accumulated normal.");
            normals[i] = accumulatedNormals[i].Unit();
        }
        return new TriangleMesh(positions, indices, normals, budget);
    }
}
