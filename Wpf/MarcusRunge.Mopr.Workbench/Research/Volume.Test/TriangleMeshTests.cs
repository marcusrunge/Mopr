using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class TriangleMeshTests
{
    private static readonly Vector3D[] Positions = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)];
    private static readonly Vector3D[] Normals = [new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)];
    private static readonly int[] Indices = [0, 1, 2];

    [Fact] public void EmptyMeshIsValid()
    {
        var mesh = new TriangleMesh([], [], []);
        Assert.Equal(0, mesh.VertexCount);
        Assert.Equal(0, mesh.TriangleCount);
    }

    [Fact] public void ValidTrianglePreservesPhysicalCoordinatesAndNormals()
    {
        var mesh = new TriangleMesh(Positions, Indices, Normals);
        Assert.Equal(3, mesh.VertexCount);
        Assert.Equal(1, mesh.TriangleCount);
        Assert.Equal(new Vector3D(1, 0, 0), mesh.Positions.Span[1]);
        Assert.Equal(new Vector3D(0, 0, 1), mesh.Normals.Span[2]);
        Assert.Equal(2, mesh.TriangleIndices.Span[2]);
    }

    [Fact] public void ConstructorCopiesInputCollections()
    {
        var positions = (Vector3D[])Positions.Clone();
        var indices = (int[])Indices.Clone();
        var normals = (Vector3D[])Normals.Clone();
        var mesh = new TriangleMesh(positions, indices, normals);
        positions[0] = new(99, 99, 99);
        indices[0] = 2;
        normals[0] = new(1, 0, 0);
        Assert.Equal(new Vector3D(0, 0, 0), mesh.Positions.Span[0]);
        Assert.Equal(0, mesh.TriangleIndices.Span[0]);
        Assert.Equal(new Vector3D(0, 0, 1), mesh.Normals.Span[0]);
    }

    [Fact] public void InvalidIndicesAndDegenerateTrianglesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new TriangleMesh(Positions, [0, 1], Normals));
        Assert.Throws<ArgumentException>(() => new TriangleMesh(Positions, [0, 1, 3], Normals));
        Assert.Throws<ArgumentException>(() => new TriangleMesh(Positions, [0, 1, 1], Normals));
        Assert.Throws<ArgumentException>(() => new TriangleMesh([new(0, 0, 0), new(1, 0, 0), new(2, 0, 0)], Indices, Normals));
        Assert.Throws<ArgumentException>(() => new TriangleMesh(Positions, [], Normals));
    }

    [Fact] public void InvalidPositionsAndNormalsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new TriangleMesh([new(double.NaN, 0, 0), Positions[1], Positions[2]], Indices, Normals));
        Assert.Throws<ArgumentException>(() => new TriangleMesh(Positions, Indices, [new(0, 0, 0), Normals[1], Normals[2]]));
        Assert.Throws<ArgumentException>(() => new TriangleMesh(Positions, Indices, []));
    }

    [Fact] public void BudgetIsValidatedAndEnforced()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshResourceBudget(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshResourceBudget(1, int.MaxValue));
        Assert.Throws<MeshBudgetExceededException>(() => new TriangleMesh(Positions, Indices, Normals, new MeshResourceBudget(2, 1)));
        Assert.Throws<MeshBudgetExceededException>(() => new TriangleMesh(Positions, Indices, Normals, new MeshResourceBudget(3, 0)));
    }
}
