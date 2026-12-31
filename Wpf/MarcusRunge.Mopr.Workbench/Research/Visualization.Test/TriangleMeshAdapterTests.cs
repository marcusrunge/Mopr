using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Test;

public sealed class TriangleMeshAdapterTests
{
    private static TriangleMesh CreateMesh(double offset = 0) => new(
        [new(offset + 10, 20, 30), new(offset + 14, 20, 30), new(offset + 10, 26, 30)],
        [0, 1, 2],
        [new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)]);

    [Fact]
    public void PreservesVertexAndTriangleTopologyAndTransformsNormals()
    {
        var source = CreateMesh();
        var converted = new TriangleMeshAdapter().Convert(source, TestContext.Current.CancellationToken);

        Assert.Equal(source.VertexCount, converted.VertexCount);
        Assert.Equal(source.TriangleCount, converted.TriangleCount);
        Assert.Equal(source.TriangleIndices.ToArray(), converted.TriangleIndices.ToArray());
        Assert.Equal(source.Normals.Length, converted.Normals.Length);
        Assert.Equal(new Vector3D(-12, -23, 30), converted.RenderingOrigin);
        Assert.Equal(new System.Numerics.Vector3(2, 3, 0), converted.Positions.Span[0]);
        Assert.Equal(new System.Numerics.Vector3(-2, 3, 0), converted.Positions.Span[1]);
        Assert.Equal(new System.Numerics.Vector3(2, -3, 0), converted.Positions.Span[2]);
        Assert.All(converted.Normals.ToArray(), normal => Assert.Equal(new System.Numerics.Vector3(0, 0, 1), normal));
        Assert.Equal(new Vector3D(4, 6, 0), converted.BoundsSize);
    }

    [Fact]
    public void PreservesWindingAndSourceMeshWhileCenteringLargeTranslations()
    {
        var source = CreateMesh(1_000_000_000);
        var originalPositions = source.Positions.ToArray();
        var originalNormals = source.Normals.ToArray();
        var originalIndices = source.TriangleIndices.ToArray();
        var converted = new TriangleMeshAdapter().Convert(source, TestContext.Current.CancellationToken);

        Assert.Equal(originalPositions, source.Positions.ToArray());
        Assert.Equal(originalNormals, source.Normals.ToArray());
        Assert.Equal(originalIndices, source.TriangleIndices.ToArray());
        Assert.Equal(new Vector3D(-1_000_000_012, -23, 30), converted.RenderingOrigin);
        Assert.True(converted.MaximumPositionErrorMillimetres <= RenderingResourceBudget.DefaultMaxPositionErrorMillimetres);

        var inputCross = (source.Positions.Span[1] - source.Positions.Span[0]).Cross(source.Positions.Span[2] - source.Positions.Span[0]);
        var p = converted.Positions.Span;
        var outputCross = (new Vector3D(p[1].X - p[0].X, p[1].Y - p[0].Y, p[1].Z - p[0].Z))
            .Cross(new Vector3D(p[2].X - p[0].X, p[2].Y - p[0].Y, p[2].Z - p[0].Z));
        Assert.True(inputCross.Dot(outputCross) > 0);
    }

    [Fact]
    public void EmptyMeshHasNoBoundsAndNoBuffers()
    {
        var converted = new TriangleMeshAdapter().Convert(new TriangleMesh([], [], []), TestContext.Current.CancellationToken);
        Assert.Equal(0, converted.VertexCount);
        Assert.Equal(0, converted.TriangleCount);
        Assert.False(converted.HasBounds);
        Assert.Equal(default, converted.RenderingOrigin);
        Assert.Equal(0, converted.EstimatedBufferBytes);
        Assert.Null(CameraFitCalculator.Fit(converted, 1.5));
    }

    [Fact]
    public void RenderingBudgetDefaultsRemainIndependentOfExtractionBudget()
    {
        var renderingBudget = new RenderingResourceBudget();
        var extractionBudget = new MeshResourceBudget();
        var restrictiveRenderingBudget = new RenderingResourceBudget(maxVertices: 2, maxTriangles: 1);

        Assert.Equal(1_000_000, renderingBudget.MaxVertices);
        Assert.Equal(2_000_000, renderingBudget.MaxTriangles);
        Assert.Equal(256L * 1024 * 1024, renderingBudget.MaxEstimatedBytes);
        Assert.Equal(0.001, renderingBudget.MaxPositionErrorMillimetres);
        Assert.Equal(1_000_000, extractionBudget.MaxVertices);
        Assert.Equal(2_000_000, extractionBudget.MaxTriangles);
        Assert.Equal(2, restrictiveRenderingBudget.MaxVertices);
        Assert.Equal(1, restrictiveRenderingBudget.MaxTriangles);
    }

    [Fact]
    public void EnforcesVertexTriangleAndEstimatedBufferLimits()
    {
        var mesh = CreateMesh();
        Assert.Throws<InvalidOperationException>(() => new TriangleMeshAdapter(new RenderingResourceBudget(maxVertices: 2)).Convert(mesh, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() => new TriangleMeshAdapter(new RenderingResourceBudget(maxTriangles: 0)).Convert(mesh, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() => new TriangleMeshAdapter(new RenderingResourceBudget(maxEstimatedBytes: 200)).Convert(mesh, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void AcceptsExactResourceBudgetBoundaryAndRejectsOneByteBelowIt()
    {
        var mesh = CreateMesh();
        const long expectedWorkingSetBytes = 492;

        var accepted = new TriangleMeshAdapter(new RenderingResourceBudget(
            maxVertices: 3, maxTriangles: 1, maxEstimatedBytes: expectedWorkingSetBytes))
            .Convert(mesh, TestContext.Current.CancellationToken);

        Assert.Equal(expectedWorkingSetBytes, accepted.EstimatedBufferBytes);
        Assert.Throws<InvalidOperationException>(() => new TriangleMeshAdapter(new RenderingResourceBudget(
            maxVertices: 3, maxTriangles: 1, maxEstimatedBytes: expectedWorkingSetBytes - 1))
            .Convert(mesh, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void WorkingSetEstimateUsesCheckedArithmetic()
    {
        Assert.Throws<InvalidOperationException>(() => TriangleMeshAdapter.EstimateWorkingSetBytes(long.MaxValue, 0));
        Assert.Throws<InvalidOperationException>(() => TriangleMeshAdapter.EstimateWorkingSetBytes(0, long.MaxValue));
    }

    [Fact]
    public void ConvertsBoundedLargeMeshWithoutChangingItsTopology()
    {
        const int triangleCount = 10_000;
        var positions = new Vector3D[triangleCount * 3];
        var normals = new Vector3D[positions.Length];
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
        var mesh = new TriangleMesh(positions, indices, normals);

        var converted = new TriangleMeshAdapter(new RenderingResourceBudget(
            maxVertices: positions.Length, maxTriangles: triangleCount, maxEstimatedBytes: 5_000_000))
            .Convert(mesh, TestContext.Current.CancellationToken);

        Assert.Equal(positions.Length, converted.VertexCount);
        Assert.Equal(triangleCount, converted.TriangleCount);
        Assert.Equal(indices, converted.TriangleIndices.ToArray());
        Assert.Equal(new System.Numerics.Vector3(-4_999.25f, 0.25f, 0), converted.Positions.Span[^3]);
        Assert.True(converted.EstimatedBufferBytes <= 5_000_000);
    }

    [Fact]
    public void RejectsFloatOverflowAndExcessivePositionError()
    {
        var wide = new TriangleMesh(
            [new(0, 0, 0), new(1e39, 0, 0), new(0, 1, 0)],
            [0, 1, 2],
            [new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)]);
        Assert.Throws<InvalidOperationException>(() => new TriangleMeshAdapter().Convert(wide, TestContext.Current.CancellationToken));

        var fractional = new TriangleMesh(
            [new(0, 0, 0), new(123456.789, 0, 0), new(0, 98765.4321, 0)],
            [0, 1, 2],
            [new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)]);
        Assert.Throws<InvalidOperationException>(() => new TriangleMeshAdapter(
            new RenderingResourceBudget(maxPositionErrorMillimetres: 1e-8)).Convert(fractional, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ObservesCancellationBeforeAndDuringBufferConversion()
    {
        // Explicit test-owned tokens are required to deterministically exercise cancellation.
#pragma warning disable xUnit1051
        var adapter = new TriangleMeshAdapter();
        using var preCancelled = new CancellationTokenSource();
        preCancelled.Cancel();
        Assert.Throws<OperationCanceledException>(() => adapter.Convert(CreateMesh(), preCancelled.Token));

        const int vertexCount = 300_000;
        var positions = new Vector3D[vertexCount];
        var normals = new Vector3D[vertexCount];
        var indices = new int[vertexCount];
        for (int i = 0; i < vertexCount; i += 3)
        {
            positions[i] = new(0, 0, 0);
            positions[i + 1] = new(1, 0, 0);
            positions[i + 2] = new(0, 1, 0);
            normals[i] = normals[i + 1] = normals[i + 2] = new(0, 0, 1);
            indices[i] = i;
            indices[i + 1] = i + 1;
            indices[i + 2] = i + 2;
        }
        var largeMesh = new TriangleMesh(positions, indices, normals);
        using var cancellation = new CancellationTokenSource();
        int processedVertices = 0;
        Assert.Throws<OperationCanceledException>(() => adapter.Convert(largeMesh, cancellation.Token, processed =>
        {
            processedVertices = processed;
            cancellation.Cancel();
        }));
        Assert.Equal(4096, processedVertices);
#pragma warning restore xUnit1051
    }
}
