using FellowOakDicom;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class DicomFrameGeometryExtractorTests
{
    private static DicomDataset BaseDataset(int frameCount) => new DicomDataset()
        .AddOrUpdate(DicomTag.SeriesInstanceUID, "1.2.3")
        .AddOrUpdate(DicomTag.FrameOfReferenceUID, "1.2.4")
        .AddOrUpdate(DicomTag.Rows, (ushort)2)
        .AddOrUpdate(DicomTag.Columns, (ushort)3)
        .AddOrUpdate(DicomTag.NumberOfFrames, frameCount.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static DicomDataset Position(double z) => new DicomDataset()
        .AddOrUpdate(DicomTag.ImagePositionPatient, 10.0, 20.0, z);

    private static DicomDataset Shared() => new DicomDataset()
        .Add(new DicomSequence(DicomTag.PlaneOrientationSequence,
            new DicomDataset().AddOrUpdate(DicomTag.ImageOrientationPatient, 1.0, 0.0, 0.0, 0.0, 1.0, 0.0)))
        .Add(new DicomSequence(DicomTag.PixelMeasuresSequence,
            new DicomDataset().AddOrUpdate(DicomTag.PixelSpacing, 0.7, 0.4)));

    [Fact] public void EnhancedFramesUseSharedOrientationAndPerFramePositions()
    {
        var dataset = BaseDataset(3)
            .Add(new DicomSequence(DicomTag.SharedFunctionalGroupsSequence, Shared()))
            .Add(new DicomSequence(DicomTag.PerFrameFunctionalGroupsSequence,
                new DicomDataset().Add(new DicomSequence(DicomTag.PlanePositionSequence, Position(4))),
                new DicomDataset().Add(new DicomSequence(DicomTag.PlanePositionSequence, Position(0))),
                new DicomDataset().Add(new DicomSequence(DicomTag.PlanePositionSequence, Position(2)))));
        var frames = DicomFrameGeometryExtractor.Extract(dataset, TestContext.Current.CancellationToken);
        var stack = DicomStackGeometryValidator.Validate(frames, TestContext.Current.CancellationToken);
        Assert.Equal([1, 2, 0], stack.SortedFrameIndices);
        Assert.Equal(new Vector3D(0.4, 0.7, 2), stack.Geometry.Spacing);
    }

    [Fact] public void MissingPerFramePositionIsRejected()
    {
        var dataset = BaseDataset(2)
            .Add(new DicomSequence(DicomTag.SharedFunctionalGroupsSequence, Shared()))
            .Add(new DicomSequence(DicomTag.PerFrameFunctionalGroupsSequence,
                new DicomDataset().Add(new DicomSequence(DicomTag.PlanePositionSequence, Position(0))),
                new DicomDataset()));
        Assert.Throws<ArgumentException>(() => DicomFrameGeometryExtractor.Extract(dataset));
    }

    [Fact] public void IncorrectPerFrameCountIsRejected()
    {
        var dataset = BaseDataset(2).Add(new DicomSequence(DicomTag.PerFrameFunctionalGroupsSequence, new DicomDataset()));
        Assert.Throws<ArgumentException>(() => DicomFrameGeometryExtractor.Extract(dataset));
    }
}
