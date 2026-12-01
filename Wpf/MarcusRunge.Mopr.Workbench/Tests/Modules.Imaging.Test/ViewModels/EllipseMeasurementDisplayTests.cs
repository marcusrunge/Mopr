using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class EllipseMeasurementDisplayTests
    {
        [Fact]
        public void EllipseOverlayLabel_Should_Use_Average_When_Unselected_And_Details_When_Selected()
        {
            ViewportMeasurementViewModel measurement = CreateMeasurement();
            DicomImageFrame frame = CreateFrame();
            measurement.SetDicomFrameContext(frame);
            measurement.RefreshEllipseStatistics(frame);

            string unselected = measurement.EllipseOverlayLabelText;
            measurement.IsSelected = true;
            string selected = measurement.EllipseOverlayLabelText;

            Assert.Contains("Ø", unselected, StringComparison.Ordinal);
            Assert.Contains("n=", selected, StringComparison.Ordinal);
            Assert.Contains("30", selected, StringComparison.Ordinal);
        }

        [Fact]
        public void Missing_Frame_Should_Clear_Pixel_Statistics_And_Keep_Pixel_Axes()
        {
            ViewportMeasurementViewModel measurement = CreateMeasurement();

            measurement.SetDicomFrameContext(null);
            measurement.RefreshEllipseStatistics(null);

            Assert.False(measurement.HasEllipseStatistics);
            Assert.Equal(0, measurement.EllipsePixelCount);
            Assert.Null(measurement.EllipseMinimum);
            Assert.Null(measurement.EllipseMaximum);
            Assert.Null(measurement.EllipseAverage);
            Assert.Equal(6, measurement.EllipseMajorAxis, 10);
            Assert.Equal(4, measurement.EllipseMinorAxis, 10);
            Assert.Equal(EllipseAxisUnit.Pixels, measurement.EllipseAxisUnit);
            Assert.False(string.IsNullOrWhiteSpace(measurement.EllipseStatisticsDetailsText));
        }

        [Fact]
        public void RefreshEllipseStatistics_Should_Expose_Statistics_Axes_And_Orientation()
        {
            ViewportMeasurementViewModel measurement = CreateMeasurement();
            DicomImageFrame frame = CreateFrame();

            measurement.SetDicomFrameContext(frame);
            measurement.RefreshEllipseStatistics(frame);

            Assert.True(measurement.HasEllipseStatistics);
            Assert.True(measurement.EllipsePixelCount > 0);
            Assert.NotNull(measurement.EllipseMinimum);
            Assert.NotNull(measurement.EllipseMaximum);
            Assert.NotNull(measurement.EllipseAverage);
            Assert.Equal(3, measurement.EllipseMajorAxis, 10);
            Assert.Equal(2, measurement.EllipseMinorAxis, 10);
            Assert.Equal(EllipseAxisUnit.Millimeters, measurement.EllipseAxisUnit);
            Assert.Equal(30, measurement.EllipseOrientationDegrees);
            Assert.Contains("30", measurement.EllipseOrientationText, StringComparison.Ordinal);
            Assert.Contains("HU", measurement.EllipseAverageText, StringComparison.Ordinal);
        }

        private static DicomImageFrame CreateFrame()
        {
            double[] values = new double[81];
            for (int index = 0; index < values.Length; index++) values[index] = index;

            return new DicomImageFrame("test.dcm", "1.2.3", 0, 1, 9, 9, values, null, null, "MONOCHROME2", "CT") { PixelSpacingX = 0.5, PixelSpacingY = 0.5 };
        }

        private static ViewportMeasurementViewModel CreateMeasurement() => ViewportMeasurementViewModel.CreateLoadedEllipse(Guid.NewGuid(), new EllipseMeasurementData { Center = new Point2D { X = 4.5, Y = 4.5 }, Width = 6, Height = 4, RotationDegrees = 30 }, null, null, DateTime.UtcNow, null);
    }
}