using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class MprRobustnessTests
{
    private static ScalarVolume CreateVolume(int width = 2, int height = 2, int depth = 2)
    {
        var geometry = new VolumeGeometry(new(100, -50, 20), new(0.5, 0.5, 1), VolumeOrientation.Identity);
        var volume = new ScalarVolume(width, height, depth, geometry);
        for (int z = 0; z < depth; z++)
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++) volume[x, y, z] = (short)(x + 10 * y + 100 * z);
        return volume;
    }

    [Fact]
    public void ExactOuterVoxelCentresRemainValidForBothSamplers()
    {
        var volume = CreateVolume();
        Assert.Equal(111, VolumeSampler.Nearest(volume, new(1, 1, 1), -50));
        Assert.Equal(111, VolumeSampler.Trilinear(volume, new(1, 1, 1), -50));
        Assert.Equal(0, VolumeSampler.Trilinear(volume, new(0, 0, 0), -50));
        Assert.Equal(55.5, VolumeSampler.Trilinear(volume, new(0.5, 0.5, 0.5), -50));
    }

    [Fact]
    public void JustOutsideAnyFaceReturnsBackgroundWithoutExtrapolation()
    {
        var volume = CreateVolume();
        var outside = new[]
        {
            new Vector3D(-0.0001, 0.5, 0.5), new(1.0001, 0.5, 0.5),
            new(0.5, -0.0001, 0.5), new(0.5, 1.0001, 0.5),
            new(0.5, 0.5, -0.0001), new(0.5, 0.5, 1.0001),
            new(double.PositiveInfinity, 0, 0), new(0, double.NaN, 0)
        };
        foreach (var point in outside)
        {
            Assert.Equal(-777, VolumeSampler.Nearest(volume, point, -777));
            Assert.Equal(-777, VolumeSampler.Trilinear(volume, point, -777));
        }
    }

    [Fact]
    public void SingleVoxelVolumeHasNoArtificialNeighbour()
    {
        var volume = CreateVolume(1, 1, 1);
        volume[0, 0, 0] = 321;
        Assert.Equal(321, VolumeSampler.Trilinear(volume, new(0, 0, 0)));
        Assert.Equal(-9, VolumeSampler.Trilinear(volume, new(0, 0, 0.00001), -9));
        var plane = MprStandardPlanes.Axial(volume.Geometry.Origin, 1, 1, 1, 1);
        Assert.Equal(321, MprReconstructor.Trilinear(volume, plane)[0, 0]);
    }

    [Fact]
    public void OutputLimitRejectsLargeImagesBeforeAllocation()
    {
        var volume = CreateVolume();
        var plane = MprStandardPlanes.Axial(volume.Geometry.Origin, 1, 1, 8192, 8192);
        Assert.Throws<ArgumentOutOfRangeException>(() => MprReconstructor.Nearest(volume, plane));
        Assert.Throws<ArgumentOutOfRangeException>(() => MprReconstructor.Trilinear(volume, plane));
        Assert.Equal(32 * 1024 * 1024, MprReconstructor.MaximumOutputPixels);
    }

    [Fact]
    public void PlaneRejectsOverflowingDimensionsAndNonFiniteExtent()
    {
        var centre = new Vector3D(0, 0, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => MprStandardPlanes.Axial(centre, 1, 1, int.MaxValue, 2));
        Assert.ThrowsAny<ArgumentException>(() => MprStandardPlanes.Axial(centre, double.MaxValue, 1, 4, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => MprStandardPlanes.Coronal(centre, 1, double.NaN, 2, 2));
    }

    [Fact]
    public void CancellationIsHonouredBeforeImageAllocation()
    {
        var volume = CreateVolume();
        var plane = MprStandardPlanes.Axial(volume.Geometry.Origin, 0.5, 0.5, 1024, 1024);
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => MprReconstructor.Nearest(volume, plane, cancellationToken: source.Token));
        Assert.Throws<OperationCanceledException>(() => MprReconstructor.Trilinear(volume, plane, cancellationToken: source.Token));
    }

    [Fact]
    public void ReconstructionDoesNotModifySourceVolume()
    {
        var volume = CreateVolume();
        var original = volume.Voxels.ToArray();
        var plane = MprStandardPlanes.Axial(volume.Geometry.ToPatient(new(0.5, 0.5, 0.5)), 0.25, 0.25, 3, 3);
        _ = MprReconstructor.Trilinear(volume, plane, -100, TestContext.Current.CancellationToken);
        Assert.Equal(original, volume.Voxels.ToArray());
    }
}
