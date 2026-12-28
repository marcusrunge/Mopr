using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class MarchingCubesGeometryReferenceTests
{
    private const short Inside = 100;
    private const short Outside = -100;

    private static ScalarVolume Create(int size = 33, Vector3D? spacing = null, Vector3D? origin = null, VolumeOrientation? orientation = null)
        => new(size, size, size, new VolumeGeometry(origin ?? new(0, 0, 0), spacing ?? new(1, 1, 1), orientation ?? VolumeOrientation.Identity));

    private static (Vector3D Min, Vector3D Max) Bounds(TriangleMesh mesh)
    {
        Assert.True(mesh.VertexCount > 0);
        var min = new Vector3D(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        var max = new Vector3D(double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity);
        foreach (var p in mesh.Positions.Span)
        {
            min = new(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
            max = new(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
        }
        return (min, max);
    }

    private static void Close(double expected, double actual, double tolerance) => Assert.InRange(actual, expected - tolerance, expected + tolerance);

    private static void ClosedAndOriented(TriangleMesh mesh)
    {
        Assert.True(mesh.TriangleCount > 0);
        var edges = new Dictionary<(int A, int B), (int Count, int Balance)>();
        var indices = mesh.TriangleIndices.Span;
        for (int t = 0; t < indices.Length; t += 3)
        {
            var a = mesh.Positions.Span[indices[t]];
            var b = mesh.Positions.Span[indices[t + 1]];
            var c = mesh.Positions.Span[indices[t + 2]];
            Assert.True((b - a).Cross(c - a).Length > 1e-12);
            for (int e = 0; e < 3; e++)
            {
                int start = indices[t + e], end = indices[t + (e + 1) % 3];
                var key = (Math.Min(start, end), Math.Max(start, end));
                edges.TryGetValue(key, out var previous);
                edges[key] = (previous.Count + 1, previous.Balance + (start < end ? 1 : -1));
            }
        }
        Assert.All(edges.Values, edge => { Assert.Equal(2, edge.Count); Assert.Equal(0, edge.Balance); });
        foreach (var normal in mesh.Normals.Span) Close(1, normal.Length, 1e-6);
    }

    [Fact] public void SphereHasPhysicalRadiusCentreAndClosedSurface()
    {
        var volume = Create();
        var centre = new Vector3D(16, 16, 16);
        SyntheticVolumes.Sphere(volume, centre, 8, Inside, Outside);
        var mesh = MarchingCubesExtractor.Extract(volume, 0, cancellationToken: TestContext.Current.CancellationToken);
        ClosedAndOriented(mesh);
        var (min, max) = Bounds(mesh);
        Close(centre.X, (min.X + max.X) / 2, 0.6);
        Close(centre.Y, (min.Y + max.Y) / 2, 0.6);
        Close(centre.Z, (min.Z + max.Z) / 2, 0.6);
        Close(16, max.X - min.X, 2);
        Close(16, max.Y - min.Y, 2);
        Close(16, max.Z - min.Z, 2);
        foreach (var p in mesh.Positions.Span) Close(8, (p - centre).Length, 1.5);
    }

    [Fact] public void CubeHasExpectedPhysicalDimensionsAndClosedSurface()
    {
        var volume = Create();
        SyntheticVolumes.Cube(volume, new(16, 16, 16), 12, Inside, Outside);
        var mesh = MarchingCubesExtractor.Extract(volume, 0, cancellationToken: TestContext.Current.CancellationToken);
        ClosedAndOriented(mesh);
        var (min, max) = Bounds(mesh);
        Close(12, max.X - min.X, 2);
        Close(12, max.Y - min.Y, 2);
        Close(12, max.Z - min.Z, 2);
        Close(16, (min.X + max.X) / 2, 0.5);
    }

    [Fact] public void CylinderHasExpectedRadiusHeightAndClosedSurface()
    {
        var volume = Create();
        SyntheticVolumes.Cylinder(volume, new(16, 16, 16), 6, 14, new(0, 0, 1), Inside, Outside);
        var mesh = MarchingCubesExtractor.Extract(volume, 0, cancellationToken: TestContext.Current.CancellationToken);
        ClosedAndOriented(mesh);
        var (min, max) = Bounds(mesh);
        Close(12, max.X - min.X, 2);
        Close(12, max.Y - min.Y, 2);
        Close(14, max.Z - min.Z, 2);
    }

    [Fact] public void AnisotropicRotatedAndTranslatedVolumePreservesLpsGeometry()
    {
        var orientation = new VolumeOrientation(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1));
        var volume = Create(33, new(2, 1, 3), new(100, -80, 40), orientation);
        var centre = volume.Geometry.ToPatient(new(16, 16, 16));
        SyntheticVolumes.Sphere(volume, centre, 8, Inside, Outside);
        var mesh = MarchingCubesExtractor.Extract(volume, 0, cancellationToken: TestContext.Current.CancellationToken);
        ClosedAndOriented(mesh);
        var (min, max) = Bounds(mesh);
        Close(centre.X, (min.X + max.X) / 2, 1.5);
        Close(centre.Y, (min.Y + max.Y) / 2, 1.5);
        Close(centre.Z, (min.Z + max.Z) / 2, 1.5);
        foreach (var p in mesh.Positions.Span) Close(8, (p - centre).Length, 3.5);
    }

    [Fact] public void CheckerboardAmbiguityIsDeterministicAndNeverEmitsDegenerateTriangles()
    {
        var volume = Create(5);
        for (int k = 0; k < volume.Depth; k++)
        for (int j = 0; j < volume.Height; j++)
        for (int i = 0; i < volume.Width; i++) volume[i, j, k] = (i + j + k) % 2 == 0 ? Inside : Outside;
        var a = MarchingCubesExtractor.Extract(volume, 0);
        var b = MarchingCubesExtractor.Extract(volume, 0);
        Assert.Equal(a.Positions.ToArray(), b.Positions.ToArray());
        Assert.Equal(a.TriangleIndices.ToArray(), b.TriangleIndices.ToArray());
        Assert.True(a.TriangleCount > 0);
        var indices = a.TriangleIndices.Span;
        for (int t = 0; t < indices.Length; t += 3)
        {
            var p = a.Positions.Span[indices[t]];
            var q = a.Positions.Span[indices[t + 1]];
            var r = a.Positions.Span[indices[t + 2]];
            Assert.True((q - p).Cross(r - p).Length > 1e-12);
        }
    }
}
