using FellowOakDicom;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class DicomGeometryHardeningTests
{
    private static DicomDataset Group(DicomTag sequence, DicomTag attribute, params double[] values) =>
        new DicomDataset().Add(new DicomSequence(sequence, new DicomDataset().AddOrUpdate(attribute, values)));

    private static DicomDataset Root() => new DicomDataset()
        .AddOrUpdate(DicomTag.SeriesInstanceUID, "1.2.3")
        .AddOrUpdate(DicomTag.FrameOfReferenceUID, "1.2.4")
        .AddOrUpdate(DicomTag.Rows, (ushort)2)
        .AddOrUpdate(DicomTag.Columns, (ushort)3)
        .AddOrUpdate(DicomTag.NumberOfFrames, "2");

    private static DicomDataset Shared() => new DicomDataset()
        .Add(new DicomSequence(DicomTag.PlaneOrientationSequence,
            new DicomDataset().AddOrUpdate(DicomTag.ImageOrientationPatient, 1.0, 0, 0, 0, 1, 0)))
        .Add(new DicomSequence(DicomTag.PixelMeasuresSequence,
            new DicomDataset().AddOrUpdate(DicomTag.PixelSpacing, 0.7, 0.4)));

    [Fact] public void PerFrameOrientationAndSpacingOverrideSharedValues()
    {
        var perFrame0 = Group(DicomTag.PlanePositionSequence, DicomTag.ImagePositionPatient, 0, 0, 0)
            .Add(new DicomSequence(DicomTag.PlaneOrientationSequence,
                new DicomDataset().AddOrUpdate(DicomTag.ImageOrientationPatient, 0.0, 1, 0, 0, 0, 1)))
            .Add(new DicomSequence(DicomTag.PixelMeasuresSequence,
                new DicomDataset().AddOrUpdate(DicomTag.PixelSpacing, 1.2, 0.6)));
        var perFrame1 = Group(DicomTag.PlanePositionSequence, DicomTag.ImagePositionPatient, 2, 0, 0)
            .Add(new DicomSequence(DicomTag.PlaneOrientationSequence,
                new DicomDataset().AddOrUpdate(DicomTag.ImageOrientationPatient, 0.0, 1, 0, 0, 0, 1)))
            .Add(new DicomSequence(DicomTag.PixelMeasuresSequence,
                new DicomDataset().AddOrUpdate(DicomTag.PixelSpacing, 1.2, 0.6)));
        var dataset = Root().Add(new DicomSequence(DicomTag.SharedFunctionalGroupsSequence, Shared()))
            .Add(new DicomSequence(DicomTag.PerFrameFunctionalGroupsSequence, perFrame0, perFrame1));
        var frames = DicomFrameGeometryExtractor.Extract(dataset, TestContext.Current.CancellationToken);
        var stack = DicomStackGeometryValidator.Validate(frames, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3D(0.6, 1.2, 2), stack.Geometry.Spacing);
        Assert.Equal(new Vector3D(2, 0, 0), stack.Geometry.ToPatient(new(0, 0, 1)));
    }

    [Fact] public void InconsistentPerFrameOrientationIsRejected()
    {
        var first = Group(DicomTag.PlanePositionSequence, DicomTag.ImagePositionPatient, 0, 0, 0);
        var second = Group(DicomTag.PlanePositionSequence, DicomTag.ImagePositionPatient, 0, 0, 2)
            .Add(new DicomSequence(DicomTag.PlaneOrientationSequence,
                new DicomDataset().AddOrUpdate(DicomTag.ImageOrientationPatient, 0.0, 1, 0, -1, 0, 0)));
        var dataset = Root().Add(new DicomSequence(DicomTag.SharedFunctionalGroupsSequence, Shared()))
            .Add(new DicomSequence(DicomTag.PerFrameFunctionalGroupsSequence, first, second));
        var frames = DicomFrameGeometryExtractor.Extract(dataset, TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() => DicomStackGeometryValidator.Validate(frames));
    }

    [Fact] public void LargePatientCoordinatesDoNotCauseFalseDuplicates()
    {
        var result = SlicePositions.Analyze([new(0, 0, 1_000_000), new(0, 0, 1_000_002), new(0, 0, 1_000_004)], new(0, 0, 1));
        Assert.False(result.HasDuplicates);
        Assert.True(result.IsUniform);
    }

    [Fact] public void SubToleranceSliceSeparationIsRejectedAsDuplicate()
    {
        var result = SlicePositions.Analyze([new(0, 0, 0), new(0, 0, 0.000001)], new(0, 0, 1));
        Assert.True(result.HasDuplicates);
    }
}
