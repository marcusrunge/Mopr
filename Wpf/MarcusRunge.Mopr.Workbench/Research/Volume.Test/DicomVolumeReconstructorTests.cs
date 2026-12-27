using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class DicomVolumeReconstructorTests
{
    private static ValidatedDicomStack Stack() => new(
        new VolumeGeometry(new(10, 20, 30), new(0.5, 0.8, 2), VolumeOrientation.Identity), 2, 2, [2, 0, 1]);

    [Fact] public void CopiesFramesInSpatialOrderWithoutIntensityConversion()
    {
        var frames = new short[][] { [10, 11, 12, 13], [20, 21, 22, 23], [-100, -99, -98, -97] };
        var volume = DicomVolumeReconstructor.Reconstruct(Stack(), (index, _) => frames[index], 24, TestContext.Current.CancellationToken);
        Assert.Equal(-100, volume[0, 0, 0]);
        Assert.Equal(-97, volume[1, 1, 0]);
        Assert.Equal(10, volume[0, 0, 1]);
        Assert.Equal(23, volume[1, 1, 2]);
        Assert.Equal(new Vector3D(10.5, 20.8, 32), volume.PatientPosition(1, 1, 1));
    }

    [Fact] public void RejectsMemoryLimitBeforeReadingPixels()
    {
        bool called = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => DicomVolumeReconstructor.Reconstruct(Stack(), (_, _) => { called = true; return new short[4]; }, 23));
        Assert.False(called);
    }

    [Fact] public void RejectsWrongFrameLength() => Assert.Throws<ArgumentException>(() =>
        DicomVolumeReconstructor.Reconstruct(Stack(), (_, _) => new short[3], 24));

    [Fact] public void RejectsInvalidFramePermutation() => Assert.Throws<ArgumentException>(() =>
        DicomVolumeReconstructor.Reconstruct(Stack() with { SortedFrameIndices = [0, 0, 1] }, (_, _) => new short[4], 24));

    [Fact] public void HonorsCancellationBeforeAllocation()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => DicomVolumeReconstructor.Reconstruct(Stack(), (_, _) => new short[4], 24, source.Token));
    }
}
