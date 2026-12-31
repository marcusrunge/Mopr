using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark.Test;

public sealed class ResearchCancellationTests
{
    [Fact]
    public void DicomReconstructionStopsBetweenFramesAndCanRunAgain()
    {
        var geometry = new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity);
        var stack = new ValidatedDicomStack(geometry, 2, 2, [0, 1, 2]);
        ReadOnlyMemory<short>[] frames = [new short[4], new short[4], new short[4]];
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        int requestedFrames = 0;

        Assert.Throws<OperationCanceledException>(() => DicomVolumeReconstructor.Reconstruct(stack, (index, _) =>
        {
            requestedFrames++;
            if (index == 0) source.Cancel();
            return frames[index];
        }, 64, source.Token));
        Assert.Equal(1, requestedFrames);

        var completed = DicomVolumeReconstructor.Reconstruct(stack, (index, _) => frames[index], 64, TestContext.Current.CancellationToken);
        Assert.Equal(2, completed.Width);
        Assert.Equal(2, completed.Height);
        Assert.Equal(3, completed.Depth);
    }
}
