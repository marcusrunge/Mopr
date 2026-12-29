using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33MeshBuilderTests
{
    private static ScalarVolume Volume()
    {
        var volume = new ScalarVolume(3, 3, 3, new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity));
        volume[0, 0, 0] = 100;
        return volume;
    }

    [Fact] public void ThreeCrossingEdgesProduceOneTriangleWithUnitNormals()
    {
        var builder = new Mc33MeshBuilder(Volume(), 50, new MeshResourceBudget(3, 1));
        builder.AddTriangle(0, 0, 0, 0, 3, 8, cancellationToken: TestContext.Current.CancellationToken);
        var mesh = builder.Build(TestContext.Current.CancellationToken);
        Assert.Equal(3, mesh.VertexCount);
        Assert.Equal(1, mesh.TriangleCount);
        foreach (var normal in mesh.Normals.Span) Assert.InRange(normal.Length, 0.999999, 1.000001);
    }

    [Fact] public void SharedEdgesAreReusedAcrossTriangles()
    {
        var builder = new Mc33MeshBuilder(Volume(), 50, new MeshResourceBudget(3, 2));
        builder.AddTriangle(0, 0, 0, 0, 3, 8);
        builder.AddTriangle(0, 0, 0, 0, 3, 8);
        var mesh = builder.Build();
        Assert.Equal(3, mesh.VertexCount);
        Assert.Equal(2, mesh.TriangleCount);
    }

    [Fact] public void FailedVertexBudgetDoesNotMutateTheBuilder()
    {
        var builder = new Mc33MeshBuilder(Volume(), 50, new MeshResourceBudget(2, 2));
        Assert.Throws<MeshBudgetExceededException>(() => builder.AddTriangle(0, 0, 0, 0, 3, 8));
        var mesh = builder.Build();
        Assert.Equal(0, mesh.VertexCount);
        Assert.Equal(0, mesh.TriangleCount);
    }

    [Fact] public void FailedTriangleBudgetDoesNotMutateTheBuilder()
    {
        var builder = new Mc33MeshBuilder(Volume(), 50, new MeshResourceBudget(3, 0));
        Assert.Throws<MeshBudgetExceededException>(() => builder.AddTriangle(0, 0, 0, 0, 3, 8));
        Assert.Equal(0, builder.Build().VertexCount);
    }

    [Fact] public void CancellationBeforeEmissionLeavesAnEmptyMesh()
    {
        var builder = new Mc33MeshBuilder(Volume(), 50, new MeshResourceBudget());
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => builder.AddTriangle(0, 0, 0, 0, 3, 8, cancellationToken: source.Token));
        Assert.Equal(0, builder.Build().TriangleCount);
    }

    [Fact] public void MissingInteriorPositionIsRejected()
    {
        var builder = new Mc33MeshBuilder(Volume(), 50, new MeshResourceBudget());
        Assert.Throws<ArgumentException>(() => builder.AddTriangle(0, 0, 0, 0, 3, 12));
    }
}
