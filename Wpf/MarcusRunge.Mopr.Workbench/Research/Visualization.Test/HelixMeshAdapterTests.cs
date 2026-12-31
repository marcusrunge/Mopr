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
    public void CancelsAndClearsPartiallyPreparedHelixGeometry()
    {
        const int triangleCount = 2_000;
        var positions = new MarcusRunge.Mopr.Workbench.Research.Volume.Vector3D[triangleCount * 3];
        var normals = new MarcusRunge.Mopr.Workbench.Research.Volume.Vector3D[positions.Length];
        var indices = new int[positions.Length];
        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            int vertex = triangle * 3;
            positions[vertex] = new(triangle, 0, 0);
            positions[vertex + 1] = new(triangle + 0.5, 0, 0);
            positions[vertex + 2] = new(triangle, 0.5, 0);
            normals[vertex] = normals[vertex + 1] = normals[vertex + 2] = new(0, 0, 1);
            indices[vertex] = vertex;
            indices[vertex + 1] = vertex + 1;
            indices[vertex + 2] = vertex + 2;
        }
        var prepared = new TriangleMeshAdapter().Convert(new TriangleMesh(positions, indices, normals), TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        int processedPositions = 0;

#pragma warning disable xUnit1051 // A test-owned token is canceled by the deterministic progress hook.
        Assert.Throws<OperationCanceledException>(() => HelixMeshAdapter.CreateGeometry(prepared, cancellation.Token, processed =>
        {
            processedPositions = processed;
            cancellation.Cancel();
        }));
#pragma warning restore xUnit1051

        Assert.Equal(4096, processedPositions);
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
