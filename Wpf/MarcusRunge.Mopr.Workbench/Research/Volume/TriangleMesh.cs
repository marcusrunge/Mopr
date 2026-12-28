namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Immutable triangle mesh with vertex positions in millimetres in DICOM-LPS patient coordinates.</summary>
public sealed class TriangleMesh
{
    private readonly Vector3D[] positions;
    private readonly Vector3D[] normals;
    private readonly int[] triangleIndices;

    public int VertexCount => positions.Length;
    public int TriangleCount => triangleIndices.Length / 3;
    public ReadOnlyMemory<Vector3D> Positions => positions;
    public ReadOnlyMemory<Vector3D> Normals => normals;
    public ReadOnlyMemory<int> TriangleIndices => triangleIndices;

    public TriangleMesh(IReadOnlyList<Vector3D> positions, IReadOnlyList<int> triangleIndices, IReadOnlyList<Vector3D> normals, MeshResourceBudget? budget = null)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(triangleIndices);
        ArgumentNullException.ThrowIfNull(normals);
        budget ??= new MeshResourceBudget();

        if (positions.Count > budget.MaxVertices) throw new MeshBudgetExceededException("Vertex count exceeds the mesh resource budget.");
        if (triangleIndices.Count % 3 != 0) throw new ArgumentException("Triangle index count must be divisible by three.", nameof(triangleIndices));
        if ((long)triangleIndices.Count / 3 > budget.MaxTriangles) throw new MeshBudgetExceededException("Triangle count exceeds the mesh resource budget.");
        if (normals.Count != positions.Count) throw new ArgumentException("Each vertex must have exactly one normal.", nameof(normals));
        if (positions.Count > 0 && triangleIndices.Count == 0) throw new ArgumentException("Unreferenced vertices are not allowed.", nameof(positions));

        // Validate before allocating the public result, so failed construction never exposes a partial mesh.
        for (int i = 0; i < positions.Count; i++)
        {
            if (!positions[i].IsFinite) throw new ArgumentException("Vertex positions must be finite.", nameof(positions));
            if (!normals[i].IsFinite || !double.IsFinite(normals[i].Length) || Math.Abs(normals[i].Length - 1) > 1e-6)
                throw new ArgumentException("Vertex normals must be finite unit vectors.", nameof(normals));
        }

        var referenced = new bool[positions.Count];
        for (int i = 0; i < triangleIndices.Count; i += 3)
        {
            int a = triangleIndices[i], b = triangleIndices[i + 1], c = triangleIndices[i + 2];
            if ((uint)a >= (uint)positions.Count || (uint)b >= (uint)positions.Count || (uint)c >= (uint)positions.Count)
                throw new ArgumentException("Triangle indices must reference existing vertices.", nameof(triangleIndices));
            if (a == b || b == c || a == c) throw new ArgumentException("Triangles must use three distinct vertices.", nameof(triangleIndices));
            var cross = (positions[b] - positions[a]).Cross(positions[c] - positions[a]);
            if (!cross.IsFinite || !double.IsFinite(cross.Length) || cross.Length <= 0)
                throw new ArgumentException("Triangles must have a finite, nonzero physical area.", nameof(triangleIndices));
            referenced[a] = referenced[b] = referenced[c] = true;
        }
        if (Array.Exists(referenced, used => !used)) throw new ArgumentException("Unreferenced vertices are not allowed.", nameof(positions));

        this.positions = Copy(positions);
        this.normals = Copy(normals);
        this.triangleIndices = Copy(triangleIndices);
    }

    private static T[] Copy<T>(IReadOnlyList<T> source)
    {
        var result = new T[source.Count];
        for (int i = 0; i < result.Length; i++) result[i] = source[i];
        return result;
    }
}
