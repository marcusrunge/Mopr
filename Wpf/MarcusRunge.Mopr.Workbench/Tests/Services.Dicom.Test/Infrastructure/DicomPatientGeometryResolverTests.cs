using FellowOakDicom;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Infrastructure;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Services.Dicom.Test.Infrastructure;

public sealed class DicomPatientGeometryResolverTests
{
    [Fact]
    public void Resolve_ClassicSingleFrame_ReturnsGeometry()
    {
        var dataset = CreateGeometryDataset([2.0, 0.5], [10.0, 20.0, 30.0], [1.0, 0.0, 0.0, 0.0, 1.0, 0.0]);

        var geometry = DicomPatientGeometryResolver.Resolve(dataset, 0);

        Assert.NotNull(geometry);
        Assert.Equal(0.5, geometry.PixelSpacingX);
        Assert.Equal(2, geometry.PixelSpacingY);
        Assert.Equal(30, geometry.ImagePosition.Z);
    }

    [Fact]
    public void Resolve_SharedFunctionalGroups_ReturnsGeometry()
    {
        var dataset = new DicomDataset
        {
            new DicomSequence(DicomTag.SharedFunctionalGroupsSequence, CreateFunctionalGroup([1.5, 0.75], [1.0, 2.0, 3.0], [1.0, 0.0, 0.0, 0.0, 1.0, 0.0]))
        };

        var geometry = DicomPatientGeometryResolver.Resolve(dataset, 0);

        Assert.NotNull(geometry);
        Assert.Equal(0.75, geometry.PixelSpacingX);
        Assert.Equal(1.5, geometry.PixelSpacingY);
    }

    [Fact]
    public void Resolve_PerFrameOverridesSharedComponentByComponent()
    {
        var dataset = new DicomDataset
        {
            new DicomSequence(DicomTag.SharedFunctionalGroupsSequence, CreateFunctionalGroup([2.0, 1.0], [10.0, 20.0, 30.0], [1.0, 0.0, 0.0, 0.0, 1.0, 0.0]))
        };
        var firstFrame = new DicomDataset
        {
            new DicomSequence(DicomTag.PlanePositionSequence, new DicomDataset().Add(DicomTag.ImagePositionPatient, 100.0, 200.0, 300.0))
        };
        dataset.Add(new DicomSequence(DicomTag.PerFrameFunctionalGroupsSequence, firstFrame));

        var geometry = DicomPatientGeometryResolver.Resolve(dataset, 0);

        Assert.NotNull(geometry);
        Assert.Equal(100, geometry.ImagePosition.X);
        Assert.Equal(1, geometry.PixelSpacingX);
        Assert.Equal(2, geometry.PixelSpacingY);
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void Resolve_MissingRequiredComponent_ReturnsNull(bool spacing, bool position, bool orientation)
    {
        var dataset = new DicomDataset();
        if (spacing) dataset.Add(DicomTag.PixelSpacing, 1.0, 1.0);
        if (position) dataset.Add(DicomTag.ImagePositionPatient, 0.0, 0.0, 0.0);
        if (orientation) dataset.Add(DicomTag.ImageOrientationPatient, 1.0, 0.0, 0.0, 0.0, 1.0, 0.0);

        Assert.Null(DicomPatientGeometryResolver.Resolve(dataset, 0));
    }

    private static DicomDataset CreateGeometryDataset(double[] spacing, double[] position, double[] orientation) => new DicomDataset().Add(DicomTag.PixelSpacing, spacing).Add(DicomTag.ImagePositionPatient, position).Add(DicomTag.ImageOrientationPatient, orientation);

    private static DicomDataset CreateFunctionalGroup(double[] spacing, double[] position, double[] orientation)
    {
        var group = new DicomDataset
        {
            new DicomSequence(DicomTag.PixelMeasuresSequence, new DicomDataset().Add(DicomTag.PixelSpacing, spacing)),
            new DicomSequence(DicomTag.PlanePositionSequence, new DicomDataset().Add(DicomTag.ImagePositionPatient, position)),
            new DicomSequence(DicomTag.PlaneOrientationSequence, new DicomDataset().Add(DicomTag.ImageOrientationPatient, orientation))
        };
        return group;
    }
    [Theory]
    [InlineData(null, true)]
    [InlineData("BIPED", true)]
    [InlineData("QUADRUPED", false)]
    public void Resolve_AnatomicalOrientationType_ControlsBipedAxisLabels(string? anatomicalOrientationType, bool expected)
    {
        var dataset = CreateGeometryDataset([1.0, 1.0], [0.0, 0.0, 0.0], [1.0, 0.0, 0.0, 0.0, 1.0, 0.0]);
        if (anatomicalOrientationType is not null) dataset.Add(DicomTag.AnatomicalOrientationType, anatomicalOrientationType);

        var geometry = DicomPatientGeometryResolver.Resolve(dataset, 0);

        Assert.NotNull(geometry);
        Assert.Equal(expected, geometry.UsesBipedPatientAxes);
    }

}
