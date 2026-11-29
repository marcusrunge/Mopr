using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class RectangleRoiStatisticsCalculatorTests
    {
        [Fact]
        public void Axis_Aligned_Rectangle_Should_Count_Pixel_Centers_And_Compute_Statistics()
        {
            DicomImageFrame frame = CreateFrame(5, 5, Enumerable.Range(0, 25).Select(value => (double)value).ToArray());
            RectangleRoiStatistics result = RectangleRoiStatisticsCalculator.Calculate(frame, CreateRectangle(2.5, 2.5, 2, 2));

            Assert.Equal(9, result.PixelCount);
            Assert.Equal(6, result.Minimum);
            Assert.Equal(18, result.Maximum);
            Assert.InRange(result.Average!.Value, 11.999999999, 12.000000001);
        }

        [Fact]
        public void Rotated_Rectangle_Should_Use_Exact_Local_Coordinate_Inclusion()
        {
            DicomImageFrame frame = CreateFrame(5, 5, Enumerable.Repeat(1.0, 25).ToArray());
            RectangleRoiStatistics result = RectangleRoiStatisticsCalculator.Calculate(frame, CreateRectangle(2.5, 2.5, 2, 2, 45));

            Assert.True(result.PixelCount > 0);
            Assert.Equal(1, result.Minimum);
            Assert.Equal(1, result.Maximum);
            Assert.Equal(1, result.Average);
        }

        [Fact]
        public void Partially_Outside_Rectangle_Should_Bound_Iteration_To_Existing_Pixels()
        {
            DicomImageFrame frame = CreateFrame(3, 3, Enumerable.Range(0, 9).Select(value => (double)value).ToArray());
            RectangleRoiStatistics result = RectangleRoiStatisticsCalculator.Calculate(frame, CreateRectangle(0.5, 0.5, 2, 2));

            Assert.Equal(4, result.PixelCount);
            Assert.Equal(0, result.Minimum);
            Assert.Equal(4, result.Maximum);
            Assert.Equal(2, result.Average);
        }

        [Fact]
        public void NonFinite_Values_Should_Be_Ignored_And_Empty_Roi_Should_Have_Null_Statistics()
        {
            DicomImageFrame frame = CreateFrame(2, 2, [double.NaN, 2, double.PositiveInfinity, double.NegativeInfinity]);
            RectangleRoiStatistics result = RectangleRoiStatisticsCalculator.Calculate(frame, CreateRectangle(1, 1, 2, 2));
            RectangleRoiStatistics outside = RectangleRoiStatisticsCalculator.Calculate(frame, CreateRectangle(20, 20, 2, 2));

            Assert.Equal(1, result.PixelCount);
            Assert.Equal(2, result.Minimum);
            Assert.Equal(2, result.Maximum);
            Assert.Equal(2, result.Average);
            Assert.Equal(0, outside.PixelCount);
            Assert.Null(outside.Minimum);
            Assert.Null(outside.Maximum);
            Assert.Null(outside.Average);
        }

        [Fact]
        public void Inconsistent_Frame_Values_Should_Return_Empty_Statistics_Without_Indexing()
        {
            DicomImageFrame frame = CreateFrame(3, 3, [1, 2]);
            RectangleRoiStatistics result = RectangleRoiStatisticsCalculator.Calculate(frame, CreateRectangle(1, 1, 2, 2));

            Assert.Equal(0, result.PixelCount);
            Assert.False(result.HasValues);
        }

        private static RectangleMeasurementData CreateRectangle(double centerX, double centerY, double width, double height, double rotation = 0) => new()
        {
            Center = new Point2D { X = centerX, Y = centerY },
            Width = width,
            Height = height,
            RotationDegrees = rotation
        };

        private static DicomImageFrame CreateFrame(int width, int height, double[] values) => new("test.dcm", "1.2.3", 0, 1, width, height, values, null, null, "MONOCHROME2", "CT");
    }
}
