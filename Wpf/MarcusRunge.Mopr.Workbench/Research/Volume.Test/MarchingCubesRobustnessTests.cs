using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class MarchingCubesRobustnessTests
{
    private static ScalarVolume Create(int size) => new(size, size, size, new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity));

    private static void FillCheckerboard(ScalarVolume volume)
    {
        for (int k = 0; k < volume.Depth; k++)
        for (int j = 0; j < volume.Height; j++)
        for (int i = 0; i < volume.Width; i++) volume[i, j, k] = (i + j + k) % 2 == 0 ? (short)100 : (short)-100;
    }

    [Fact] public void VertexBudgetFailsWithoutReturningPartialMesh()
    {
        var volume = Create(9);
        FillCheckerboard(volume);
        Assert.Throws<MeshBudgetExceededException>(() => MarchingCubesExtractor.Extract(volume, 0, new MeshResourceBudget(8, 100_000), TestContext.Current.CancellationToken));
    }

    [Fact] public void TriangleBudgetFailsWithoutReturningPartialMesh()
    {
        var volume = Create(9);
        FillCheckerboard(volume);
        Assert.Throws<MeshBudgetExceededException>(() => MarchingCubesExtractor.Extract(volume, 0, new MeshResourceBudget(100_000, 8), TestContext.Current.CancellationToken));
    }

    [Fact] public void ExactIsoAtEveryVoxelDoesNotProduceInvalidTriangles()
    {
        var volume = Create(7);
        volume[3, 3, 3] = 100;
        var mesh = MarchingCubesExtractor.Extract(volume, 0, cancellationToken: TestContext.Current.CancellationToken);
        var indices = mesh.TriangleIndices.Span;
        for (int t = 0; t < indices.Length; t += 3)
        {
            var a = mesh.Positions.Span[indices[t]];
            var b = mesh.Positions.Span[indices[t + 1]];
            var c = mesh.Positions.Span[indices[t + 2]];
            Assert.True((b - a).Cross(c - a).Length > 1e-12);
        }
        var repeated = MarchingCubesExtractor.Extract(volume, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(mesh.TriangleIndices.ToArray(), repeated.TriangleIndices.ToArray());
        Assert.Equal(mesh.Positions.ToArray(), repeated.Positions.ToArray());
    }

    [Fact] public void SingleVoxelAxisHasNoCellsAndProducesEmptyMesh()
    {
        var volume = new ScalarVolume(1, 16, 16, new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity));
        volume[0, 8, 8] = 100;
        var mesh = MarchingCubesExtractor.Extract(volume, 50, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, mesh.VertexCount);
        Assert.Equal(0, mesh.TriangleCount);
    }

    [Fact] public async Task CancellationInterruptsLargeExtractionAsync()
    {
        // A large constant volume exercises cancellation in the cell loop without allocating a large mesh.
        var volume = Create(160);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var operation = Task.Run(() => MarchingCubesExtractor.Extract(volume, 0.5, cancellationToken: cancellation.Token), CancellationToken.None);
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(10));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await operation);
    }

    [Fact] public void ZeroBudgetsPermitAnEmptyMesh()
    {
        var volume = Create(3);
        var mesh = MarchingCubesExtractor.Extract(volume, 0, new MeshResourceBudget(0, 0), TestContext.Current.CancellationToken);
        Assert.Equal(0, mesh.VertexCount);
        Assert.Equal(0, mesh.TriangleCount);
    }
}
