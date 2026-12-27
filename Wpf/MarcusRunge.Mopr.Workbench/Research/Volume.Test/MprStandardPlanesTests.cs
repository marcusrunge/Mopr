using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class MprStandardPlanesTests
{
    [Fact]
    public void AxialUsesPatientXAndYAndConstantZ()
    {
        var plane = MprStandardPlanes.Axial(new(1, 1, 1), 1, 1, 3, 3);
        Assert.Equal(new Vector3D(0, 0, 1), plane.PatientPosition(0, 0));
        Assert.Equal(new Vector3D(2, 2, 1), plane.PatientPosition(2, 2));
        Assert.Equal(new Vector3D(0, 0, 1), plane.Normal);
    }

    [Fact]
    public void CoronalUsesPatientXAndNegativeZAndConstantY()
    {
        var plane = MprStandardPlanes.Coronal(new(1, 1, 1), 1, 1, 3, 3);
        Assert.Equal(new Vector3D(0, 1, 2), plane.PatientPosition(0, 0));
        Assert.Equal(new Vector3D(2, 1, 0), plane.PatientPosition(2, 2));
        Assert.Equal(new Vector3D(0, 1, 0), plane.Normal);
    }

    [Fact]
    public void SagittalUsesPatientYAndNegativeZAndConstantX()
    {
        var plane = MprStandardPlanes.Sagittal(new(1, 1, 1), 1, 1, 3, 3);
        Assert.Equal(new Vector3D(1, 0, 2), plane.PatientPosition(0, 0));
        Assert.Equal(new Vector3D(1, 2, 0), plane.PatientPosition(2, 2));
        Assert.Equal(new Vector3D(-1, 0, 0), plane.Normal);
    }

    [Fact]
    public void AllThreePlanesReconstructExpectedPhysicalGradients()
    {
        var volume = new ScalarVolume(3, 3, 3, new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity));
        for (int z = 0; z < 3; z++)
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++) volume[x, y, z] = (short)(10 * x + 20 * y + 40 * z);
        var centre = new Vector3D(1, 1, 1);
        var axial = MprReconstructor.Nearest(volume, MprStandardPlanes.Axial(centre, 1, 1, 3, 3));
        var coronal = MprReconstructor.Nearest(volume, MprStandardPlanes.Coronal(centre, 1, 1, 3, 3));
        var sagittal = MprReconstructor.Nearest(volume, MprStandardPlanes.Sagittal(centre, 1, 1, 3, 3));
        Assert.Equal(new double[] { 40, 50, 60, 60, 70, 80, 80, 90, 100 }, axial.Pixels.ToArray());
        Assert.Equal(new double[] { 100, 110, 120, 60, 70, 80, 20, 30, 40 }, coronal.Pixels.ToArray());
        Assert.Equal(new double[] { 90, 110, 130, 50, 70, 90, 10, 30, 50 }, sagittal.Pixels.ToArray());
    }

    [Fact]
    public void EvenDimensionsCentreOnHalfPixelAndRespectSpacing()
    {
        var plane = MprStandardPlanes.Axial(new(10, 20, 30), 0.5, 2, 2, 2);
        Assert.Equal(new Vector3D(9.75, 19, 30), plane.PatientPosition(0, 0));
        Assert.Equal(new Vector3D(10.25, 21, 30), plane.PatientPosition(1, 1));
    }

    [Fact]
    public void InvalidParametersAreRejected()
    {
        Assert.Throws<ArgumentException>(() => MprStandardPlanes.Axial(new(double.NaN, 0, 0), 1, 1, 3, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => MprStandardPlanes.Coronal(new(0, 0, 0), 0, 1, 3, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => MprStandardPlanes.Sagittal(new(0, 0, 0), 1, 1, 0, 3));
    }
}
