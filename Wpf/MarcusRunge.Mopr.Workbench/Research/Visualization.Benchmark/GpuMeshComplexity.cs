namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;

public static class GpuMeshComplexity
{
    public static string Classify(int vertexCount, int triangleCount)
    {
        if (vertexCount < 0) throw new ArgumentOutOfRangeException(nameof(vertexCount));
        if (triangleCount < 0) throw new ArgumentOutOfRangeException(nameof(triangleCount));
        if (triangleCount >= 250_000 || vertexCount >= 500_000) return "large";
        if (triangleCount < 25_000 && vertexCount < 50_000) return "small";
        return "medium";
    }
}
