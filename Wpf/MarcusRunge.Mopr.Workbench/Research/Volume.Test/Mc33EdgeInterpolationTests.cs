using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33EdgeInterpolationTests
{
    private static ScalarVolume Create(VolumeGeometry? geometry = null)
        => new(3, 3, 3, geometry ?? new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity));

    [Fact] public void CrossingIsInterpolatedInPatientMillimetres()
    {
        var geometry = new VolumeGeometry(new(10, 20, 30), new(2, 3, 4), VolumeOrientation.Identity);
        var volume = Create(geometry);
        volume[0, 0, 0] = -100;
        volume[1, 0, 0] = 100;
        Assert.Equal(new Vector3D(11, 20, 30), Mc33EdgeInterpolation.Interpolate(volume, 0, 0, 0, 0, 0));
    }

    [Fact] public void RotatedGeometryIsAppliedOnlyThroughVolumeGeometry()
    {
        var orientation = new VolumeOrientation(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1));
        var volume = Create(new VolumeGeometry(new(10, 20, 30), new(2, 3, 4), orientation));
        volume[0, 0, 0] = -100;
        volume[1, 0, 0] = 100;
        Assert.Equal(new Vector3D(10, 21, 30), Mc33EdgeInterpolation.Interpolate(volume, 0, 0, 0, 0, 0));
    }

    [Fact] public void ExactIsoEndpointIsDeterministic()
    {
        var volume = Create();
        volume[0, 0, 0] = 0;
        volume[1, 0, 0] = 100;
        Assert.Equal(new Vector3D(0, 0, 0), Mc33EdgeInterpolation.Interpolate(volume, 0, 0, 0, 0, 0));
    }

    [Fact] public void NonCrossingAndInvalidInputsAreRejected()
    {
        var volume = Create();
        Assert.Throws<ArgumentException>(() => Mc33EdgeInterpolation.Interpolate(volume, 0, 0, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33EdgeInterpolation.Interpolate(volume, 0, 0, 0, 0, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33EdgeInterpolation.Interpolate(volume, 0, 0, 0, 12, 0));
    }
}
