using MarcusRunge.Mopr.Workbench.Services.Dicom;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Services.Dicom.Test.Services;

public sealed class PatientCoordinateServiceTests
{
    [Fact]
    public void TryMap_ValidGeometry_ReturnsPatientCoordinate()
    {
        var service = new DicomFactory().Create().PatientCoordinateService!;
        var geometry = new DicomPatientGeometry(0.5, 2, new PatientCoordinate(10, 20, 30), new PatientDirection(1, 0, 0), new PatientDirection(0, 1, 0));

        bool mapped = service.TryMap(geometry, 4, 3, out var coordinate);

        Assert.True(mapped);
        Assert.Equal(12, coordinate.X, 10);
        Assert.Equal(26, coordinate.Y, 10);
        Assert.Equal(30, coordinate.Z, 10);
    }

    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.PositiveInfinity)]
    public void TryMap_NonFinitePixelCoordinate_ReturnsFalse(double pixelX, double pixelY)
    {
        var service = new DicomFactory().Create().PatientCoordinateService!;
        var geometry = new DicomPatientGeometry(1, 1, new PatientCoordinate(0, 0, 0), new PatientDirection(1, 0, 0), new PatientDirection(0, 1, 0));

        Assert.False(service.TryMap(geometry, pixelX, pixelY, out _));
    }
}