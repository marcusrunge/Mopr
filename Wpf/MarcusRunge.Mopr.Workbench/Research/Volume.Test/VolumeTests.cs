using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class VolumeTests
{
    private static VolumeGeometry Geometry(Vector3D? spacing = null, VolumeOrientation? orientation = null, Vector3D? origin = null) => new(origin ?? new(0, 0, 0), spacing ?? new(1, 1, 1), orientation ?? VolumeOrientation.Identity);
    private static void Close(double expected, double actual, double tolerance = 1e-9) => Assert.InRange(actual, expected - tolerance, expected + tolerance);
    private static void Close(Vector3D expected, Vector3D actual, double tolerance = 1e-9) { Close(expected.X, actual.X, tolerance); Close(expected.Y, actual.Y, tolerance); Close(expected.Z, actual.Z, tolerance); }
    private static ScalarVolume Small() => new(7, 7, 7, Geometry());

    [Fact] public void ReferenceDimensionsAndExtents()
    {
        var volume = new ScalarVolume(128, 128, 128, Geometry(new(0.5, 0.5, 1)));
        Assert.Equal(2097152, volume.Length);
        Close(new(63.5, 63.5, 127), volume.PatientPosition(127, 127, 127));
        Close(64, volume.Width * volume.Geometry.Spacing.X);
        Close(64, volume.Height * volume.Geometry.Spacing.Y);
        Close(128, volume.Depth * volume.Geometry.Spacing.Z);
    }
    [Fact] public void IndexingIsXFastestAndValuesAreIndependent()
    {
        var v = new ScalarVolume(3, 4, 5, Geometry());
        Assert.Equal(0, v.IndexOf(0, 0, 0)); Assert.Equal(1, v.IndexOf(1, 0, 0));
        Assert.Equal(3, v.IndexOf(0, 1, 0)); Assert.Equal(12, v.IndexOf(0, 0, 1));
        v[2, 3, 4] = -123; Assert.Equal(-123, v[2, 3, 4]); Assert.Equal(0, v[0, 0, 0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => v.IndexOf(3, 0, 0));
    }
    [Fact] public void InvalidDimensionsAndOversizeAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScalarVolume(0, 1, 1, Geometry()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScalarVolume(1, -1, 1, Geometry()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScalarVolume(int.MaxValue, int.MaxValue, int.MaxValue, Geometry()));
    }
    [Fact] public void IdentityTranslationAnisotropyAndRoundTrip()
    {
        var g = Geometry(new(0.5, 2, 3), origin: new(10, -20, 30));
        Close(new(11, -14, 42), g.ToPatient(new(2, 3, 4)));
        Close(new(2.25, -3.5, 4.75), g.ToVoxel(g.ToPatient(new(2.25, -3.5, 4.75))));
    }
    [Fact] public void RotatedOrientationPreservesHandednessAndAxes()
    {
        var orientation = new VolumeOrientation(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1));
        var g = Geometry(new(2, 3, 4), orientation, new(5, 6, 7));
        Close(new(5, 8, 7), g.ToPatient(new(1, 0, 0)));
        Close(new(2, 6, 7), g.ToPatient(new(0, 1, 0)));
        Close(new(5, 6, 11), g.ToPatient(new(0, 0, 1)));
        Close(new(2.5, -3.25, 4.5), g.ToVoxel(g.ToPatient(new(2.5, -3.25, 4.5))));
        var rotated = new ScalarVolume(3, 4, 5, g);
        Close(new(5, 8, 7), rotated.PatientPosition(1, 0, 0));
    }
    [Fact] public void InvalidGeometryIsRejected()
    {
        Assert.Throws<ArgumentException>(() => new VolumeOrientation(new(1, 0, 0), new(1, 0, 0), new(0, 0, 1)));
        Assert.Throws<ArgumentException>(() => new VolumeOrientation(new(1, 0, 0), new(0, 1, 0), new(0, 0, -1)));
        Assert.Throws<ArgumentException>(() => new VolumeOrientation(new(double.NaN, 0, 0), new(0, 1, 0), new(0, 0, 1)));
        Assert.Throws<ArgumentException>(() => Geometry(new(0, 1, 1)));
        Assert.Throws<ArgumentException>(() => Geometry(new(double.PositiveInfinity, 1, 1)));
        Assert.Throws<ArgumentException>(() => new VolumeGeometry(new(double.NaN, 0, 0), new(1, 1, 1), VolumeOrientation.Identity));
    }
    [Fact] public void CubeIncludesBoundaryAndExcludesOutside()
    {
        var v = Small(); SyntheticVolumes.Cube(v, new(3, 3, 3), 2, 100, -10);
        Assert.Equal(100, v[2, 3, 3]); Assert.Equal(100, v[4, 4, 4]); Assert.Equal(-10, v[1, 3, 3]);
    }
    [Fact] public void SphereIncludesBoundaryAndIsDeterministic()
    {
        var a = Small(); var b = Small();
        SyntheticVolumes.Sphere(a, new(3, 3, 3), 2, 77, -2);
        SyntheticVolumes.Sphere(b, new(3, 3, 3), 2, 77, -2);
        Assert.Equal(77, a[5, 3, 3]); Assert.Equal(-2, a[5, 5, 3]);
        Assert.True(a.Voxels.SequenceEqual(b.Voxels));
    }
    [Fact] public void CylinderSupportsObliqueAxisAndCaps()
    {
        var v = Small(); SyntheticVolumes.Cylinder(v, new(3, 3, 3), 1, 4, new(1, 1, 0), 9, -9);
        Assert.Equal(9, v[3, 3, 3]); Assert.Equal(9, v[4, 4, 3]);
        Assert.Equal(-9, v[3, 3, 5]); Assert.Equal(-9, v[6, 6, 3]);
    }
    [Fact] public void InvalidShapesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SyntheticVolumes.Cube(Small(), new(0, 0, 0), 0, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SyntheticVolumes.Sphere(Small(), new(0, 0, 0), double.NaN, 1, 0));
        Assert.Throws<ArgumentException>(() => SyntheticVolumes.Cylinder(Small(), new(0, 0, 0), 1, 2, new(0, 0, 0), 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SyntheticVolumes.Cylinder(Small(), new(0, 0, 0), 1, -1, new(0, 0, 1), 1, 0));
    }
    [Fact] public void SlicePositionsSortAndRecognizeUniformSpacing()
    {
        var result = SlicePositions.Analyze([new(0, 0, 4), new(0, 0, 0), new(0, 0, 2)], new(0, 0, 1));
        Assert.True(result.IsUniform); Assert.False(result.HasDuplicates);
        Assert.Equal([1, 2, 0], result.SortedOriginalIndices); Close(2, result.NominalSpacing!.Value);
    }
    [Fact] public void SlicePositionsRecognizeNonuniformAndDuplicates()
    {
        var irregular = SlicePositions.Analyze([new(0, 0, 0), new(0, 0, 2), new(0, 0, 5)], new(0, 0, 1));
        Assert.True(irregular.IsNonUniform);
        var duplicate = SlicePositions.Analyze([new(0, 0, 0), new(0, 0, 0.000001), new(0, 0, 2)], new(0, 0, 1));
        Assert.True(duplicate.HasDuplicates); Assert.False(duplicate.IsUniform);
    }
    [Fact] public void SlicePositionsRespectToleranceAndRejectInvalidInput()
    {
        var result = SlicePositions.Analyze([new(0, 0, 0), new(0, 0, 2), new(0, 0, 4.000001)], new(0, 0, 1));
        Assert.True(result.IsUniform);
        Assert.Throws<ArgumentException>(() => SlicePositions.Analyze([new(0, 0, 0), new(0, 0, 1)], new(0, 0, 0)));
        Assert.Throws<ArgumentException>(() => SlicePositions.Analyze([new(0, 0, double.NaN), new(0, 0, 1)], new(0, 0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SlicePositions.Analyze([new(0, 0, 0), new(0, 0, 1)], new(0, 0, 1), -1));
    }
}
