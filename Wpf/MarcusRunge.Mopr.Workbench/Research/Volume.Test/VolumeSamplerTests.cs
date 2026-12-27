using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class VolumeSamplerTests
{
    private static ScalarVolume CreateVolume(VolumeGeometry? geometry = null)
    {
        var volume = new ScalarVolume(3, 3, 3, geometry ?? new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity));
        for (int z = 0; z < 3; z++)
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++) volume[x, y, z] = (short)(10 * x + 20 * y + 40 * z);
        return volume;
    }

    [Fact]
    public void NearestUsesAwayFromZeroMidpointRounding()
    {
        var volume = CreateVolume();
        Assert.Equal(10, VolumeSampler.Nearest(volume, new(0.5, 0, 0)));
        Assert.Equal(20, VolumeSampler.Nearest(volume, new(0, 0.5, 0)));
        Assert.Equal(40, VolumeSampler.Nearest(volume, new(0, 0, 0.5)));
        Assert.Equal(70, VolumeSampler.Nearest(volume, new(1, 1, 1)));
        Assert.Equal(20, VolumeSampler.Nearest(volume, new(1.5, 0, 0)));
    }

    [Fact]
    public void TrilinearExactlyReproducesLinearGradients()
    {
        var volume = CreateVolume();
        Assert.Equal(70, VolumeSampler.Trilinear(volume, new(1, 1, 1)));
        Assert.Equal(55, VolumeSampler.Trilinear(volume, new(0.5, 0.5, 1)));
        Assert.Equal(92.5, VolumeSampler.Trilinear(volume, new(1.25, 2, 1)));
        Assert.Equal(140, VolumeSampler.Trilinear(volume, new(2, 2, 2)));
    }

    [Fact]
    public void PatientSamplingRespectsRotationSpacingAndShiftedOrigin()
    {
        var orientation = new VolumeOrientation(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1));
        var volume = CreateVolume(new VolumeGeometry(new(30, -12, 8), new(0.5, 0.5, 1), orientation));
        var patient = volume.Geometry.ToPatient(new(0.5, 1.5, 1.25));
        Assert.Equal(85, VolumeSampler.TrilinearPatient(volume, patient), 10);
        Assert.Equal(90, VolumeSampler.NearestPatient(volume, patient));
    }

    [Fact]
    public void OutsideCoordinatesReturnBackgroundWithoutClamping()
    {
        var volume = CreateVolume();
        foreach (var point in new[] { new Vector3D(-0.01, 0, 0), new(2.01, 0, 0), new(0, -1, 0), new(0, 0, 3), new(double.NaN, 0, 0) })
        {
            Assert.Equal(-1234, VolumeSampler.Nearest(volume, point, -1234));
            Assert.Equal(-1234, VolumeSampler.Trilinear(volume, point, -1234));
        }
        Assert.Equal(140, VolumeSampler.Trilinear(volume, new(2, 2, 2), -1234));
        Assert.Equal(140, VolumeSampler.Nearest(volume, new(2, 2, 2), -1234));
    }

    [Fact]
    public void DegenerateDimensionsAndInvalidArgumentsAreHandled()
    {
        var single = new ScalarVolume(1, 1, 1, new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity));
        single[0, 0, 0] = 17;
        Assert.Equal(17, VolumeSampler.Trilinear(single, new(0, 0, 0)));
        Assert.Equal(-1, VolumeSampler.Trilinear(single, new(0.001, 0, 0), -1));
        Assert.Throws<ArgumentNullException>(() => VolumeSampler.Nearest(null!, new(0, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => VolumeSampler.Trilinear(single, new(0, 0, 0), double.NaN));
    }
}
