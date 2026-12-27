using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class DicomStackGeometryTests
{
    private static DicomFrameGeometry Frame(double z, Vector3D? row = null, Vector3D? column = null, Vector3D? position = null, string reference = "reference") =>
        new("series", reference, 4, 5, position ?? new Vector3D(10, 20, z), row ?? new Vector3D(1, 0, 0), column ?? new Vector3D(0, 1, 0), 0.7, 0.4);

    [Fact] public void AxialStackSortsSpatiallyAndPreservesAnisotropicSpacing()
    {
        var result = DicomStackGeometryValidator.Validate([Frame(4), Frame(0), Frame(2)], TestContext.Current.CancellationToken);
        Assert.Equal([1, 2, 0], result.SortedFrameIndices);
        Assert.Equal(new Vector3D(0.4, 0.7, 2), result.Geometry.Spacing);
        Assert.Equal(new Vector3D(10.4, 20.7, 2), result.Geometry.ToPatient(new(1, 1, 1)));
    }

    [Fact] public void ObliqueStackUsesOrientationNormal()
    {
        var row = new Vector3D(0, 1, 0);
        var column = new Vector3D(0, 0, 1);
        var result = DicomStackGeometryValidator.Validate([
            Frame(0, row, column, new(4, 10, 20)), Frame(0, row, column, new(0, 10, 20)), Frame(0, row, column, new(2, 10, 20))], TestContext.Current.CancellationToken);
        Assert.Equal([1, 2, 0], result.SortedFrameIndices);
        Assert.Equal(new Vector3D(2, 10, 20), result.Geometry.ToPatient(new(0, 0, 1)));
    }

    [Fact] public void DuplicatePositionsAreRejected() => Assert.Throws<ArgumentException>(() => DicomStackGeometryValidator.Validate([Frame(0), Frame(0), Frame(2)]));
    [Fact] public void NonuniformSpacingIsRejected() => Assert.Throws<ArgumentException>(() => DicomStackGeometryValidator.Validate([Frame(0), Frame(2), Frame(5)]));
    [Fact] public void DifferentReferenceIsRejected() => Assert.Throws<ArgumentException>(() => DicomStackGeometryValidator.Validate([Frame(0), Frame(2, reference: "other")]));
    [Fact] public void MissingGeometryIsRejected() => Assert.Throws<ArgumentException>(() => DicomStackGeometryValidator.Validate([Frame(0), Frame(2) with { RowSpacing = double.NaN }]));
    [Fact] public void InPlaneDisplacementIsRejected() => Assert.Throws<ArgumentException>(() => DicomStackGeometryValidator.Validate([Frame(0), Frame(2, position: new(11, 20, 2))]));
    [Fact] public void CancellationIsObserved()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => DicomStackGeometryValidator.Validate([Frame(0), Frame(2)], source.Token));
    }
}
