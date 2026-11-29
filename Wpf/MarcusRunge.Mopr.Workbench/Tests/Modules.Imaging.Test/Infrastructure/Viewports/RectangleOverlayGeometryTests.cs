using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using System.Windows;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class RectangleOverlayGeometryTests
    {
        [Fact]
        public void Axis_Aligned_Rectangle_Should_Return_Ordered_Image_Corners()
        {
            RectangleOverlayGeometry geometry = RectangleOverlayGeometry.Create(CreateData(0));

            Assert.Equal(new Point(8, 19), geometry.CornersImage[0]);
            Assert.Equal(new Point(12, 19), geometry.CornersImage[1]);
            Assert.Equal(new Point(12, 21), geometry.CornersImage[2]);
            Assert.Equal(new Point(8, 21), geometry.CornersImage[3]);
        }

        [Fact]
        public void Rotated_Rectangle_Should_Use_Canonical_Positive_Image_Axis_Rotation()
        {
            RectangleOverlayGeometry geometry = RectangleOverlayGeometry.Create(CreateData(45));

            Assert.Equal(45, geometry.RotationDegrees);
            Assert.Equal(9.292893218813452, geometry.CornersImage[0].X, 10);
            Assert.Equal(17.878679656440358, geometry.CornersImage[0].Y, 10);
        }

        [Fact]
        public void Rotation_Of_270_Degrees_Should_Normalize_To_90_Degrees()
        {
            RectangleOverlayGeometry geometry = RectangleOverlayGeometry.Create(CreateData(270));

            Assert.Equal(90, geometry.RotationDegrees);
            Assert.Equal(new Point(11, 18), geometry.CornersImage[0]);
        }

        [Fact]
        public void Local_And_Image_Coordinates_Should_Roundtrip()
        {
            RectangleOverlayGeometry geometry = RectangleOverlayGeometry.Create(CreateData(37));
            Point localPoint = new(1.25, -0.75);

            Point imagePoint = geometry.LocalToImage(localPoint);
            Point restoredLocalPoint = geometry.ImageToLocal(imagePoint);

            Assert.Equal(localPoint.X, restoredLocalPoint.X, 10);
            Assert.Equal(localPoint.Y, restoredLocalPoint.Y, 10);
        }

        [Theory]
        [InlineData(0, 2, 0)]
        [InlineData(2, 0, 0)]
        [InlineData(double.NaN, 2, 0)]
        [InlineData(2, double.PositiveInfinity, 0)]
        [InlineData(2, 2, double.NegativeInfinity)]
        public void Invalid_Rectangle_Data_Should_Be_Rejected(double width, double height, double rotation)
        {
            RectangleMeasurementData data = CreateData(rotation);
            data.Width = width;
            data.Height = height;

            Assert.ThrowsAny<ArgumentException>(() => RectangleOverlayGeometry.Create(data));
        }

        private static RectangleMeasurementData CreateData(double rotation) => new()
        {
            Center = new Point2D { X = 10, Y = 20 },
            Width = 4,
            Height = 2,
            RotationDegrees = rotation
        };
    }
}
