using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class MprReconstructorTests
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
    public void NearestReconstructsExpectedPixelLayout()
    {
        var volume = CreateVolume();
        var plane = new MprPlane(new(0, 0, 1), new(1, 0, 0), new(0, 1, 0), 1, 1, 3, 3);
        var image = MprReconstructor.Nearest(volume, plane);
        Assert.Equal(3, image.Width);
        Assert.Equal(3, image.Height);
        Assert.Equal(new double[] { 40, 50, 60, 60, 70, 80, 80, 90, 100 }, image.Pixels.ToArray());
        Assert.Equal(100, image[2, 2]);
    }

    [Fact]
    public void TrilinearReconstructsSubvoxelPositionsAndBackground()
    {
        var volume = CreateVolume();
        var plane = new MprPlane(new(0.5, 0.5, 1), new(1, 0, 0), new(0, 1, 0), 1, 1, 3, 3);
        var image = MprReconstructor.Trilinear(volume, plane, -100);
        Assert.Equal(55, image[0, 0]);
        Assert.Equal(85, image[1, 1]);
        Assert.Equal(-100, image[2, 0]);
        Assert.Equal(-100, image[0, 2]);
    }

    [Fact]
    public void ReconstructionUsesPatientAxesForRotatedAnisotropicVolumes()
    {
        var orientation = new VolumeOrientation(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1));
        var geometry = new VolumeGeometry(new(20, 30, 40), new(0.5, 0.5, 1), orientation);
        var volume = CreateVolume(geometry);
        var plane = new MprPlane(geometry.ToPatient(new(1, 1, 1)), new(1, 0, 0), new(0, 1, 0), 0.5, 0.5, 2, 2);
        var image = MprReconstructor.Nearest(volume, plane);
        Assert.Equal(70, image[0, 0]);
        Assert.Equal(80, image[0, 1]);
        Assert.Equal(50, image[1, 0]);
        Assert.Equal(60, image[1, 1]);
    }

    [Fact]
    public void CancellationAndOutputLimitAreEnforced()
    {
        var volume = CreateVolume();
        var plane = new MprPlane(new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), 1, 1, 3, 3);
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => MprReconstructor.Nearest(volume, plane, cancellationToken: source.Token));
        var oversized = new MprPlane(new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), 1, 1, 8192, 8192);
        Assert.Throws<ArgumentOutOfRangeException>(() => MprReconstructor.Trilinear(volume, oversized));
        Assert.Throws<ArgumentOutOfRangeException>(() => MprReconstructor.Nearest(volume, plane, double.NaN));
    }

    [Fact]
    public void ImageBoundsAreChecked()
    {
        var volume = CreateVolume();
        var plane = new MprPlane(new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), 1, 1, 2, 2);
        var image = MprReconstructor.Nearest(volume, plane);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = image[-1, 0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = image[0, 2]);
    }
}
