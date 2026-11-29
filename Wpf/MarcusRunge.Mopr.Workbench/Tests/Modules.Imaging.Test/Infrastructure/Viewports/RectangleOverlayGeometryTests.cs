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
        [InlineData(3, -8, 0, 13, 8, 8.5, 20)]
        [InlineData(2, 8, 0, 13, 8, 11.5, 20)]
        [InlineData(0, 0, -7, 10, 11, 10, 18.5)]
        [InlineData(1, 0, 7, 10, 11, 10, 21.5)]
        [InlineData(5, -8, -7, 13, 11, 8.5, 18.5)]
        [InlineData(4, 8, -7, 13, 11, 11.5, 18.5)]
        [InlineData(7, -8, 7, 13, 11, 8.5, 21.5)]
        [InlineData(6, 8, 7, 13, 11, 11.5, 21.5)]
        public void Resize_Handle_Should_Expand_From_Anchored_Opposite_Edge(int handleValue, double localX, double localY, double expectedWidth, double expectedHeight, double expectedCenterX, double expectedCenterY)
        {
            RectangleResizeHandle handle = (RectangleResizeHandle)handleValue;
            RectangleOverlayGeometry geometry = RectangleOverlayGeometry.Create(CreateResizeData());
            RectangleMeasurementData resized = geometry.Resize(handle, new Point(10 + localX, 20 + localY));

            Assert.Equal(expectedWidth, resized.Width);
            Assert.Equal(expectedHeight, resized.Height);
            Assert.Equal(expectedCenterX, resized.Center.X);
            Assert.Equal(expectedCenterY, resized.Center.Y);
            Assert.Equal(0, resized.RotationDegrees);
        }

        [Fact]
        public void Resize_Rotated_Rectangle_Should_Keep_The_Opposite_Corner_Anchored_And_Clamp_Without_Flipping()
        {
            RectangleOverlayGeometry geometry = RectangleOverlayGeometry.Create(CreateData(45));
            Point anchoredCorner = geometry.LocalToImage(new Point(2, 1));
            Point expandedPoint = geometry.LocalToImage(new Point(-4, -3));
            RectangleMeasurementData resized = geometry.Resize(RectangleResizeHandle.NorthWest, expandedPoint);
            Point resultAnchor = RectangleOverlayGeometry.Create(resized).LocalToImage(new Point(resized.Width / 2, resized.Height / 2));

            Assert.Equal(anchoredCorner.X, resultAnchor.X, 10);
            Assert.Equal(anchoredCorner.Y, resultAnchor.Y, 10);
            Assert.Equal(6, resized.Width, 10);
            Assert.Equal(4, resized.Height, 10);
            RectangleMeasurementData clamped = geometry.Resize(RectangleResizeHandle.West, new Point(20, 20));
            Assert.Equal(RectangleOverlayGeometry.MinimumDimension, clamped.Width);
            Assert.True(clamped.Width > 0);
        }

        [Fact]
        public void Rotation_Should_Apply_Delta_And_Normalize_Around_Half_Turn()
        {
            RectangleOverlayGeometry geometry = RectangleOverlayGeometry.Create(CreateData(170));
            RectangleMeasurementData rotated = geometry.Rotate(new Point(1, 0), new Point(0, 1));

            Assert.Equal(80, rotated.RotationDegrees, 10);
            Assert.Equal(10, rotated.Center.X);
            Assert.Equal(20, rotated.Center.Y);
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

        private static RectangleMeasurementData CreateResizeData() => new() { Center = new Point2D { X = 10, Y = 20 }, Width = 10, Height = 8 };
    }
}
