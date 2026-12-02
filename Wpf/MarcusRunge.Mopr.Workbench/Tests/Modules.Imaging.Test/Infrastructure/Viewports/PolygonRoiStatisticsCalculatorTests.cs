using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class PolygonRoiStatisticsCalculatorTests
    {
        [Fact]
        public void Rectangle_Should_Count_Pixel_Centers_And_Compute_Statistics()
        {
            DicomImageFrame frame = CreateFrame(4, 4, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15);

            PolygonRoiStatistics result = PolygonRoiStatisticsCalculator.Calculate(frame, Create((1, 1), (3, 1), (3, 3), (1, 3)));

            Assert.Equal(4, result.PixelCount);
            Assert.Equal(5, result.Minimum);
            Assert.Equal(10, result.Maximum);
            Assert.Equal(7.5, result.Average);
            Assert.Equal(4, result.Area, 10);
            Assert.Equal(8, result.Perimeter, 10);
            Assert.Equal(PolygonMeasurementUnit.Pixels, result.Unit);
        }

        [Fact]
        public void Triangle_Should_Include_Pixel_Centers_On_The_Contour()
        {
            DicomImageFrame frame = CreateFrame(4, 4, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);

            PolygonRoiStatistics result = PolygonRoiStatisticsCalculator.Calculate(
                frame,
                Create((0, 0), (4, 0), (0, 4)));

            // Six pixel centers lie strictly inside the triangle and four lie
            // exactly on the hypotenuse. ROI boundaries are included.
            Assert.Equal(10, result.PixelCount);
            Assert.Equal(1, result.Minimum);
            Assert.Equal(1, result.Maximum);
            Assert.Equal(1, result.Average);
        }

        [Fact]
        public void Concave_Polygon_Should_Include_Pixel_Centers_On_The_Contour()
        {
            DicomImageFrame frame = CreateFrame(4, 4, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1);

            PolygonRoiStatistics result = PolygonRoiStatisticsCalculator.Calculate(frame, Create((0, 0), (4, 0), (4, 4), (2, 2), (0, 4)));

            // Twelve pixel centers lie strictly inside the polygon and two lie
            // exactly on the diagonal notch edges. ROI boundaries are included.
            Assert.Equal(14, result.PixelCount);
            Assert.Equal(1, result.Minimum);
            Assert.Equal(1, result.Maximum);
            Assert.Equal(1, result.Average);
        }

        [Fact]
        public void Anisotropic_Spacing_Should_Calculate_Area_And_Each_Edge_In_Millimeters()
        {
            DicomImageFrame frame = CreateFrame(4, 3, new double[12]);
            frame.PixelSpacingX = 2;
            frame.PixelSpacingY = 3;

            PolygonRoiStatistics result = PolygonRoiStatisticsCalculator.Calculate(frame, Create((0, 0), (4, 0), (4, 3), (0, 3)));

            Assert.Equal(72, result.Area, 10);
            Assert.Equal(34, result.Perimeter, 10);
            Assert.Equal(PolygonMeasurementUnit.Millimeters, result.Unit);
        }

        [Fact]
        public void NonFinite_Values_Should_Be_Ignored()
        {
            DicomImageFrame frame = CreateFrame(2, 2, 1, double.NaN, double.PositiveInfinity, 4);

            PolygonRoiStatistics result = PolygonRoiStatisticsCalculator.Calculate(frame, Create((0, 0), (2, 0), (2, 2), (0, 2)));

            Assert.Equal(2, result.PixelCount);
            Assert.Equal(1, result.Minimum);
            Assert.Equal(4, result.Maximum);
            Assert.Equal(2.5, result.Average);
        }

        [Fact]
        public void Missing_Polygon_Should_Return_Empty_Statistics()
        {
            PolygonRoiStatistics result = PolygonRoiStatisticsCalculator.Calculate(null, null);

            Assert.Equal(0, result.PixelCount);
            Assert.Null(result.Minimum);
            Assert.Null(result.Maximum);
            Assert.Null(result.Average);
            Assert.False(result.HasValues);
        }

        [Fact]
        public void Inconsistent_Frame_Values_Should_Return_Empty_Pixel_Statistics()
        {
            DicomImageFrame frame = CreateFrame(2, 2, 1);

            PolygonRoiStatistics result = PolygonRoiStatisticsCalculator.Calculate(frame, Create((0, 0), (2, 0), (0, 2)));

            Assert.Equal(0, result.PixelCount);
            Assert.Null(result.Minimum);
            Assert.Null(result.Maximum);
            Assert.Null(result.Average);
            Assert.False(result.HasValues);

            // Geometry measurements remain available even if the frame pixel
            // buffer is inconsistent and therefore cannot be sampled safely.
            Assert.Equal(2, result.Area, 10);
            Assert.Equal(4 + Math.Sqrt(8), result.Perimeter, 10);
            Assert.Equal(PolygonMeasurementUnit.Pixels, result.Unit);
        }

        private static PolygonMeasurementData Create(params (double X, double Y)[] points)
        {
            var result = new PolygonMeasurementData { Points = [] };

            foreach ((double x, double y) in points)
            {
                result.Points.Add(new Point2D { X = x, Y = y });
            }

            return result;
        }

        private static DicomImageFrame CreateFrame(int width, int height, params double[] values) => new("test.dcm", "1.2.3", 0, 1, width, height, values, null, null, "MONOCHROME2", "CT");
    }
}