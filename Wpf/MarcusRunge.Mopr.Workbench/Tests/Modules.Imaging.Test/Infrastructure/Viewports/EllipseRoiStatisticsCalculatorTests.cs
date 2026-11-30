using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class EllipseRoiStatisticsCalculatorTests
    {
        [Fact]
        public void Anisotropic_Pixel_Spacing_Should_Account_For_Rotated_Axis_Directions()
        {
            DicomImageFrame frame = CreateSequentialFrame(9, 9);
            frame.PixelSpacingX = 0.5;
            frame.PixelSpacingY = 2;
            EllipseMeasurementData ellipse = CreateEllipse(4.5, 4.5, 6, 4, 90);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.Equal(12, result.MajorAxis, 10);
            Assert.Equal(2, result.MinorAxis, 10);
            Assert.Equal(EllipseAxisUnit.Millimeters, result.AxisUnit);
        }

        [Fact]
        public void Anisotropic_Pixel_Spacing_Should_Account_For_Unrotated_Axis_Directions()
        {
            DicomImageFrame frame = CreateSequentialFrame(9, 9);
            frame.PixelSpacingX = 0.5;
            frame.PixelSpacingY = 2;
            EllipseMeasurementData ellipse = CreateEllipse(4.5, 4.5, 6, 4);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.Equal(8, result.MajorAxis, 10);
            Assert.Equal(3, result.MinorAxis, 10);
            Assert.Equal(EllipseAxisUnit.Millimeters, result.AxisUnit);
        }

        [Fact]
        public void Circular_Roi_Should_Calculate_Expected_Pixel_Statistics()
        {
            DicomImageFrame frame = CreateSequentialFrame(5, 5);
            EllipseMeasurementData ellipse = CreateEllipse(2.5, 2.5, 4, 4);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.True(result.HasValues);
            Assert.Equal(13, result.PixelCount);
            Assert.Equal(2, result.Minimum);
            Assert.Equal(22, result.Maximum);
            Assert.Equal(12, result.Average!.Value, 10);
            Assert.Equal(4, result.MajorAxis);
            Assert.Equal(4, result.MinorAxis);
            Assert.Equal(EllipseAxisUnit.Pixels, result.AxisUnit);
        }

        [Fact]
        public void Completely_Outside_Ellipse_Should_Return_Empty_Statistics_And_Preserve_Axis_Information()
        {
            DicomImageFrame frame = CreateSequentialFrame(3, 3);
            EllipseMeasurementData ellipse = CreateEllipse(20, 20, 4, 2);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.False(result.HasValues);
            Assert.Equal(0, result.PixelCount);
            Assert.Null(result.Minimum);
            Assert.Null(result.Maximum);
            Assert.Null(result.Average);
            Assert.Equal(4, result.MajorAxis);
            Assert.Equal(2, result.MinorAxis);
            Assert.Equal(EllipseAxisUnit.Pixels, result.AxisUnit);
        }

        [Fact]
        public void Ellipse_With_Only_NonFinite_Values_Should_Return_Empty_Statistics()
        {
            DicomImageFrame frame = CreateFrame(
                2,
                2,
                [
                    double.NaN,
                    double.PositiveInfinity,
                    double.NegativeInfinity,
                    double.NaN
                ]);

            EllipseMeasurementData ellipse = CreateEllipse(1, 1, 2, 2);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.False(result.HasValues);
            Assert.Equal(0, result.PixelCount);
            Assert.Null(result.Minimum);
            Assert.Null(result.Maximum);
            Assert.Null(result.Average);
            Assert.Equal(2, result.MajorAxis);
            Assert.Equal(2, result.MinorAxis);
            Assert.Equal(EllipseAxisUnit.Pixels, result.AxisUnit);
        }

        [Fact]
        public void Inconsistent_Frame_Values_Should_Return_Default_Statistics_Without_Indexing()
        {
            DicomImageFrame frame = CreateFrame(3, 3, [1, 2]);
            EllipseMeasurementData ellipse = CreateEllipse(1.5, 1.5, 2, 2);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.False(result.HasValues);
            Assert.Equal(0, result.PixelCount);
            Assert.Null(result.Minimum);
            Assert.Null(result.Maximum);
            Assert.Null(result.Average);
            Assert.Equal(0, result.MajorAxis);
            Assert.Equal(0, result.MinorAxis);
        }

        [Fact]
        public void Invalid_Ellipse_Data_Should_Return_Default_Statistics()
        {
            DicomImageFrame frame = CreateSequentialFrame(3, 3);
            EllipseMeasurementData ellipse = CreateEllipse(1.5, 1.5, 0, 2);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.False(result.HasValues);
            Assert.Equal(default, result);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-1, 1)]
        [InlineData(double.NaN, 1)]
        [InlineData(double.PositiveInfinity, 1)]
        [InlineData(1, 0)]
        [InlineData(1, -1)]
        [InlineData(1, double.NaN)]
        [InlineData(1, double.PositiveInfinity)]
        public void Invalid_Pixel_Spacing_Should_Fall_Back_To_Pixels(double spacingX, double spacingY)
        {
            DicomImageFrame frame = CreateSequentialFrame(9, 9);
            frame.PixelSpacingX = spacingX;
            frame.PixelSpacingY = spacingY;
            EllipseMeasurementData ellipse = CreateEllipse(4.5, 4.5, 6, 4);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.Equal(6, result.MajorAxis);
            Assert.Equal(4, result.MinorAxis);
            Assert.Equal(EllipseAxisUnit.Pixels, result.AxisUnit);
        }

        [Fact]
        public void Isotropic_Pixel_Spacing_Should_Report_Axes_In_Millimeters()
        {
            DicomImageFrame frame = CreateSequentialFrame(9, 9);
            frame.PixelSpacingX = 0.5;
            frame.PixelSpacingY = 0.5;
            EllipseMeasurementData ellipse = CreateEllipse(4.5, 4.5, 6, 4, 35);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.Equal(3, result.MajorAxis, 10);
            Assert.Equal(2, result.MinorAxis, 10);
            Assert.Equal(EllipseAxisUnit.Millimeters, result.AxisUnit);
        }

        [Fact]
        public void Missing_Pixel_Spacing_Should_Report_Axes_In_Pixels()
        {
            DicomImageFrame frame = CreateSequentialFrame(9, 9);
            EllipseMeasurementData ellipse = CreateEllipse(4.5, 4.5, 6, 4, 35);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.Equal(6, result.MajorAxis);
            Assert.Equal(4, result.MinorAxis);
            Assert.Equal(EllipseAxisUnit.Pixels, result.AxisUnit);
        }

        [Fact]
        public void NonFinite_Pixel_Values_Should_Be_Excluded()
        {
            DicomImageFrame frame = CreateFrame(3, 3, [double.NaN, 1, double.PositiveInfinity, 3, 4, 5, double.NegativeInfinity, 7, double.NaN]);
            EllipseMeasurementData ellipse = CreateEllipse(1.5, 1.5, 2.4, 2.4);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.True(result.HasValues);
            Assert.Equal(5, result.PixelCount);
            Assert.Equal(1, result.Minimum);
            Assert.Equal(7, result.Maximum);
            Assert.Equal(4, result.Average!.Value, 10);
        }

        [Fact]
        public void Null_Frame_Or_Ellipse_Should_Return_Default_Statistics()
        {
            DicomImageFrame frame = CreateSequentialFrame(3, 3);
            EllipseMeasurementData ellipse = CreateEllipse(1.5, 1.5, 2, 2);

            EllipseRoiStatistics missingFrame = EllipseRoiStatisticsCalculator.Calculate(null, ellipse);
            EllipseRoiStatistics missingEllipse = EllipseRoiStatisticsCalculator.Calculate(frame, null);

            Assert.Equal(default, missingFrame);
            Assert.Equal(default, missingEllipse);
        }

        [Fact]
        public void Partially_Outside_Ellipse_Should_Use_Only_Available_Image_Pixels()
        {
            DicomImageFrame frame = CreateSequentialFrame(3, 3);
            EllipseMeasurementData ellipse = CreateEllipse(0.5, 0.5, 4, 4);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.True(result.HasValues);
            Assert.Equal(6, result.PixelCount);
            Assert.Equal(0, result.Minimum);
            Assert.Equal(6, result.Maximum);
            Assert.Equal(8.0 / 3.0, result.Average!.Value, 10);
        }

        [Fact]
        public void Pixels_Inside_Bounding_Rectangle_But_Outside_Ellipse_Should_Be_Excluded()
        {
            DicomImageFrame frame = CreateSequentialFrame(3, 3);
            EllipseMeasurementData ellipse = CreateEllipse(1.5, 1.5, 2.4, 2.4);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.True(result.HasValues);
            Assert.Equal(5, result.PixelCount);
            Assert.Equal(1, result.Minimum);
            Assert.Equal(7, result.Maximum);
            Assert.Equal(4, result.Average!.Value, 10);
        }

        [Fact]
        public void Rotated_Ellipse_Should_Use_Rotated_Pixel_Containment()
        {
            DicomImageFrame frame = CreateSequentialFrame(7, 7);
            EllipseMeasurementData ellipse = CreateEllipse(3.5, 3.5, 6, 2, 90);

            EllipseRoiStatistics result = EllipseRoiStatisticsCalculator.Calculate(frame, ellipse);

            Assert.True(result.HasValues);
            Assert.Equal(9, result.PixelCount);
            Assert.Equal(3, result.Minimum);
            Assert.Equal(45, result.Maximum);
            Assert.Equal(24, result.Average!.Value, 10);
        }

        private static EllipseMeasurementData CreateEllipse(double centerX, double centerY, double width, double height, double rotation = 0) => new()
        {
            Center = new Point2D { X = centerX, Y = centerY },
            Width = width,
            Height = height,
            RotationDegrees = rotation
        };

        private static DicomImageFrame CreateFrame(int width, int height, double[] values) => new("test.dcm", "1.2.3", 0, 1, width, height, values, null, null, "MONOCHROME2", "CT");

        private static DicomImageFrame CreateSequentialFrame(int width, int height)
        {
            double[] values = new double[width * height];
            for (int index = 0; index < values.Length; index++) values[index] = index;
            return CreateFrame(width, height, values);
        }
    }
}