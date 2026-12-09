using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System.ComponentModel;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels;

public sealed class PatientCoordinateMeasurementRegressionTests
{
    public static TheoryData<string, ViewportMeasurementViewModel, double, double> MeasurementScenarios => new()
    {
        { "Length midpoint", CreateLength(), 4, 6 },
        { "Inner angle vertex", CreateAngle(AngleMeasurementMode.Inner), 4, 5 },
        { "Reflex angle vertex", CreateAngle(AngleMeasurementMode.Reflex), 4, 5 },
        { "Rectangle center", ViewportMeasurementViewModel.CreateNewRectangle(Point(2, 4), Point(8, 10)), 5, 7 },
        { "Ellipse center", ViewportMeasurementViewModel.CreateNewEllipse(Point(2, 4), Point(8, 10)), 5, 7 },
        { "Polygon area centroid", CreatePolygon(), 4, 3 },
        { "Freehand area centroid", CreateFreehand(), 4, 3 },
        { "Annotation anchor", ViewportMeasurementViewModel.CreateNewAnnotation(Point(7, 9), "Marker"), 7, 9 }
    };

    [Theory]
    [MemberData(nameof(MeasurementScenarios))]
    public void TryGetPatientCoordinate_CompleteMeasurement_UsesCanonicalReferencePoint(string scenario, ViewportMeasurementViewModel measurement, double expectedX, double expectedY)
    {
        _ = scenario;
        var service = new RecordingPatientCoordinateService();
        measurement.SetDicomFrameContext(CreateFrame());

        bool mapped = measurement.TryGetPatientCoordinate(service, out var coordinate);

        Assert.True(mapped);
        Assert.Equal(expectedX, service.PixelX, 10);
        Assert.Equal(expectedY, service.PixelY, 10);
        Assert.Equal(expectedX + 100, coordinate.X, 10);
        Assert.Equal(expectedY + 200, coordinate.Y, 10);
        Assert.Equal(300, coordinate.Z, 10);
    }

    [Fact]
    public void TryGetPatientCoordinate_MissingFrameContext_ReturnsFalseWithoutCallingService()
    {
        var measurement = CreateLength();
        var service = new RecordingPatientCoordinateService();

        Assert.False(measurement.TryGetPatientCoordinate(service, out _));
        Assert.Equal(0, service.CallCount);
    }

    [Fact]
    public void TryGetPatientCoordinate_MappingUnavailable_ReturnsFalse()
    {
        var measurement = CreateLength();
        var service = new RecordingPatientCoordinateService { IsMappingAvailable = false };
        measurement.SetDicomFrameContext(CreateFrame());

        Assert.False(measurement.TryGetPatientCoordinate(service, out _));
        Assert.Equal(1, service.CallCount);
    }

    [Fact]
    public void TryGetPatientCoordinate_DoesNotMutateMeasurementOrRaisePropertyChanged()
    {
        var measurement = CreateAngle(AngleMeasurementMode.Reflex);
        var service = new RecordingPatientCoordinateService();
        measurement.SetDicomFrameContext(CreateFrame());
        DateTime? modifiedAtUtc = measurement.ModifiedAtUtc;
        List<string?> changedProperties = [];
        measurement.PropertyChanged += OnPropertyChanged;

        Assert.True(measurement.TryGetPatientCoordinate(service, out _));

        measurement.PropertyChanged -= OnPropertyChanged;
        Assert.Equal(modifiedAtUtc, measurement.ModifiedAtUtc);
        Assert.Empty(changedProperties);

        void OnPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs) => changedProperties.Add(eventArgs.PropertyName);
    }

    [Fact]
    public void SetDicomFrameContext_DoesNotMarkMeasurementModified()
    {
        var measurement = CreateLength();
        DateTime? modifiedAtUtc = measurement.ModifiedAtUtc;

        measurement.SetDicomFrameContext(CreateFrame());

        Assert.Equal(modifiedAtUtc, measurement.ModifiedAtUtc);
    }

    private static ViewportMeasurementViewModel CreateLength()
    {
        var measurement = ViewportMeasurementViewModel.CreateNewLength(Point(2, 3));
        measurement.Complete(6, 9);
        return measurement;
    }

    private static ViewportMeasurementViewModel CreateAngle(AngleMeasurementMode mode) => ViewportMeasurementViewModel.CreateLoadedAngle(Guid.NewGuid(), Point(1, 1), Point(4, 5), Point(8, 2), null, null, DateTime.UtcNow, null, mode);

    private static ViewportMeasurementViewModel CreatePolygon() => ViewportMeasurementViewModel.CreateLoadedPolygon(Guid.NewGuid(), new PolygonMeasurementData { Points = [Point(0, 0), Point(8, 0), Point(8, 6), Point(0, 6)] }, null, null, DateTime.UtcNow, null);

    private static ViewportMeasurementViewModel CreateFreehand() => ViewportMeasurementViewModel.CreateLoadedFreehand(Guid.NewGuid(), new FreehandMeasurementData { Points = [Point(0, 0), Point(8, 0), Point(8, 6), Point(0, 6)] }, null, null, DateTime.UtcNow, null);

    private static DicomImageFrame CreateFrame() => new("test.dcm", "1.2.3", 0, 1, 16, 16, new double[256], null, null, "MONOCHROME2", "CT");

    private static Point2D Point(double x, double y) => new() { X = x, Y = y };

    private sealed class RecordingPatientCoordinateService : IPatientCoordinateService
    {
        public int CallCount { get; private set; }
        public bool IsMappingAvailable { get; init; } = true;
        public double PixelX { get; private set; }
        public double PixelY { get; private set; }

        public bool TryMap(DicomImageFrame frame, double pixelX, double pixelY, out PatientCoordinate coordinate)
        {
            ArgumentNullException.ThrowIfNull(frame);
            CallCount++;
            PixelX = pixelX;
            PixelY = pixelY;
            coordinate = IsMappingAvailable ? new PatientCoordinate(pixelX + 100, pixelY + 200, 300) : default;
            return IsMappingAvailable;
        }

        public bool TryMap(DicomPatientGeometry geometry, double pixelX, double pixelY, out PatientCoordinate coordinate) => throw new NotSupportedException("The measurement integration must map through its frame context.");
    }
}
