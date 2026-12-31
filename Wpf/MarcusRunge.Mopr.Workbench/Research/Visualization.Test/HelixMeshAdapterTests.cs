using HelixToolkit.SharpDX;
using System.Windows.Threading;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Rendering;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Test;

public sealed class HelixMeshAdapterTests
{
    [Fact]
    public void CreatesTransientHelixGeometryWithoutChangingTopology()
    {
        var source = new TriangleMesh(
            [new(1, 2, 3), new(2, 2, 3), new(1, 3, 3)],
            [0, 1, 2],
            [new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)]);
        var prepared = new TriangleMeshAdapter().Convert(source, TestContext.Current.CancellationToken);
        var geometry = HelixMeshAdapter.CreateGeometry(prepared, TestContext.Current.CancellationToken);

        Assert.IsType<MeshGeometry3D>(geometry);
        Assert.Equal(source.VertexCount, geometry.Positions!.Count);
        Assert.Equal(source.VertexCount, geometry.Normals!.Count);
        Assert.Equal(source.TriangleIndices.ToArray(), geometry.TriangleIndices!.ToArray());
        Assert.True(geometry.IsTransient);
        Assert.Equal(source.VertexCount, geometry.Positions!.Count);
        Assert.Equal(source.TriangleIndices.Length, geometry.TriangleIndices!.Count);
    }

    [Fact]
    public async Task CreatesCoreGeometryOffDispatcher()
    {
        var source = new TriangleMesh(
            [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)],
            [0, 1, 2],
            [new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)]);
        var prepared = new TriangleMeshAdapter().Convert(source, TestContext.Current.CancellationToken);
        var geometry = await Task.Run(
            () => HelixMeshAdapter.CreateGeometry(prepared, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(source.VertexCount, geometry.Positions!.Count);
        Assert.False(typeof(DispatcherObject).IsAssignableFrom(typeof(MeshGeometry3D)));
    }

    [Fact]
    public void CreatesEmptyGeometryAndHonorsCancellation()
    {
        var prepared = new TriangleMeshAdapter().Convert(new TriangleMesh([], [], []), TestContext.Current.CancellationToken);
        var geometry = HelixMeshAdapter.CreateGeometry(prepared, TestContext.Current.CancellationToken);
        Assert.Empty(geometry.Positions!);
        Assert.Empty(geometry.TriangleIndices!);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
#pragma warning disable xUnit1051 // A test-owned canceled token is needed to verify adapter cancellation.
        Assert.Throws<OperationCanceledException>(() => HelixMeshAdapter.CreateGeometry(prepared, cancellation.Token));
#pragma warning restore xUnit1051
    }
}
