namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Explicit upper bounds for the mesh produced by one extraction.</summary>
public sealed class MeshResourceBudget
{
    public int MaxVertices { get; }
    public int MaxTriangles { get; }

    public MeshResourceBudget(int maxVertices = 1_000_000, int maxTriangles = 2_000_000)
    {
        if (maxVertices < 0 || maxVertices > Array.MaxLength) throw new ArgumentOutOfRangeException(nameof(maxVertices));
        if (maxTriangles < 0 || (long)maxTriangles * 3 > Array.MaxLength) throw new ArgumentOutOfRangeException(nameof(maxTriangles));
        MaxVertices = maxVertices;
        MaxTriangles = maxTriangles;
    }
}

/// <summary>Indicates that a requested mesh exceeds its configured resource budget.</summary>
public sealed class MeshBudgetExceededException : InvalidOperationException
{
    public MeshBudgetExceededException(string message) : base(message) { }
}
