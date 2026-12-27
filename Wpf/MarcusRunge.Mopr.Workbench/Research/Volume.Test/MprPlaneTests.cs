using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class MprPlaneTests
{
    [Fact]
    public void InvalidDirectionsDimensionsAndSpacingAreRejected()
    {
        static MprPlane Create(Vector3D x, Vector3D y, double sx = 1, double sy = 1, int width = 2, int height = 2) => new(new(0, 0, 0), x, y, sx, sy, width, height);
        var x = new Vector3D(1, 0, 0);
        var y = new Vector3D(0, 1, 0);
        Assert.Throws<ArgumentException>(() => Create(new(double.NaN, 0, 0), y));
        Assert.Throws<ArgumentException>(() => Create(new(2, 0, 0), y));
        Assert.Throws<ArgumentException>(() => Create(x, x));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(x, y, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(x, y, sy: double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(x, y, width: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(x, y, width: int.MaxValue, height: 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(x, y, sx: double.MaxValue, width: 3));
    }

    [Fact]
    public void PatientPlaneIsIndependentOfVolumeOrientation()
    {
        var orientation = new VolumeOrientation(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1));
        var geometry = new VolumeGeometry(new(20, 30, 40), new(0.5, 0.5, 1), orientation);
        var plane = new MprPlane(new(20, 30, 40), new(1, 0, 0), new(0, 1, 0), 0.5, 0.5, 3, 3);
        Assert.Equal(new Vector3D(20.5, 30, 40), plane.PatientPosition(1, 0));
        Assert.Equal(new Vector3D(0, -1, 0), geometry.ToVoxel(plane.PatientPosition(1, 0)));
    }

    [Fact]
    public void PixelCentresUsePatientCoordinatesAndPhysicalSpacing()
    {
        var plane = new MprPlane(new(12, -8, 3), new(1, 0, 0), new(0, 0, -1), 0.5, 2, 5, 4);
        Assert.Equal(new Vector3D(12, -8, 3), plane.PatientPosition(0, 0));
        Assert.Equal(new Vector3D(14, -8, -3), plane.PatientPosition(4, 3));
        Assert.Equal(new Vector3D(0, 1, 0), plane.Normal);
    }

    [Fact]
    public void PixelCoordinatesAreBounded()
    {
        var plane = new MprPlane(new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), 1, 1, 2, 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => plane.PatientPosition(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => plane.PatientPosition(2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => plane.PatientPosition(0, 2));
    }
}