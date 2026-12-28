using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class MprCancellationDuringReconstructionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationAfterFirstCompletedRowStopsActiveReconstruction(bool interpolate)
    {
        var geometry = new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity);
        var volume = new ScalarVolume(3, 3, 3, geometry);
        var plane = MprStandardPlanes.Axial(new(1, 1, 1), 1, 1, 3, 3);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var observedRows = new List<int>();

        void OnRowStarted(int row)
        {
            observedRows.Add(row);
            // The first row has finished, proving the computation was already running.
            if (row == 1) cancellation.Cancel();
        }

        Assert.Throws<OperationCanceledException>(() => MprReconstructor.ReconstructWithRowObserver(volume, plane, interpolate, cancellation.Token, OnRowStarted));
        Assert.Equal(new[] { 0, 1 }, observedRows);
        Assert.True(cancellation.IsCancellationRequested);
    }
}
