using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class MarchingCubesExtractorTests
{
    private static ScalarVolume Create(int size = 18, Vector3D? spacing = null, Vector3D? origin = null, VolumeOrientation? orientation = null)
        => new(size, size, size, new VolumeGeometry(origin ?? new(0, 0, 0), spacing ?? new(1, 1, 1), orientation ?? VolumeOrientation.Identity));

    [Fact] public void UniformVolumeProducesEmptyMesh()
    {
        var volume = Create(4);
        Assert.Equal(0, MarchingCubesExtractor.Extract(volume, 0).TriangleCount);
        Assert.Equal(0, MarchingCubesExtractor.Extract(volume, -1).TriangleCount);
        Assert.Equal(0, MarchingCubesExtractor.Extract(volume, 1).TriangleCount);
    }

    [Fact] public void SphereProducesClosedConsistentlyOrientedMesh()
    {
        var volume = Create();
        SyntheticVolumes.Sphere(volume, new(8.5, 8.5, 8.5), 5, 100, -100);
        var mesh = MarchingCubesExtractor.Extract(volume, 0, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(mesh.TriangleCount > 0);
        var edges = new Dictionary<(int, int), (int Count, int Direction)>();
        var triangles = mesh.TriangleIndices.Span;
        for (int t = 0; t < triangles.Length; t += 3)
        {
            for (int e = 0; e < 3; e++)
            {
                int a = triangles[t + e], b = triangles[t + (e + 1) % 3];
                var key = (Math.Min(a, b), Math.Max(a, b));
                edges.TryGetValue(key, out var state);
                edges[key] = (state.Count + 1, state.Direction + (a < b ? 1 : -1));
            }
        }
        Assert.All(edges.Values, edge => { Assert.Equal(2, edge.Count); Assert.Equal(0, edge.Direction); });
    }

    [Fact] public void RotatedAnisotropicVolumeUsesPatientCoordinates()
    {
        var orientation = new VolumeOrientation(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1));
        var volume = Create(4, new(2, 3, 4), new(10, 20, 30), orientation);
        volume[1, 1, 1] = 100;
        var mesh = MarchingCubesExtractor.Extract(volume, 50);
        Assert.True(mesh.TriangleCount > 0);
        foreach (var position in mesh.Positions.Span)
        {
            var voxel = volume.Geometry.ToVoxel(position);
            Assert.InRange(voxel.X, 0, 3); Assert.InRange(voxel.Y, 0, 3); Assert.InRange(voxel.Z, 0, 3);
        }
    }

    [Fact] public void IsoEqualityAndRepeatedRunsAreDeterministic()
    {
        var volume = Create(4);
        volume[1, 1, 1] = 100;
        var a = MarchingCubesExtractor.Extract(volume, 0);
        var b = MarchingCubesExtractor.Extract(volume, 0);
        Assert.Equal(a.Positions.ToArray(), b.Positions.ToArray());
        Assert.Equal(a.TriangleIndices.ToArray(), b.TriangleIndices.ToArray());
    }

    [Fact] public void InvalidIsoCancellationAndBudgetsAreHandled()
    {
        var volume = Create(4);
        volume[1, 1, 1] = 100;
        Assert.Throws<ArgumentOutOfRangeException>(() => MarchingCubesExtractor.Extract(volume, double.NaN));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => MarchingCubesExtractor.Extract(volume, 50, cancellationToken: cts.Token));
        Assert.Throws<MeshBudgetExceededException>(() => MarchingCubesExtractor.Extract(volume, 50, new MeshResourceBudget(2, 100)));
        Assert.Throws<MeshBudgetExceededException>(() => MarchingCubesExtractor.Extract(volume, 50, new MeshResourceBudget(100, 0)));
    }
}
