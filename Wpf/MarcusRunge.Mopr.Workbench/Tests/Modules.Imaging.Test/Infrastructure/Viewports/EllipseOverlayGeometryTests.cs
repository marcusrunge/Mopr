using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using System.Windows;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class EllipseOverlayGeometryTests
    {
        [Theory]
        [InlineData(16, 20)]
        [InlineData(4, 20)]
        [InlineData(10, 24)]
        [InlineData(10, 16)]
        public void Axis_Endpoints_Should_Be_Inside_Ellipse(double x, double y)
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            Assert.True(geometry.ContainsImagePoint(new Point(x, y)));
        }

        [Theory]
        [InlineData((int)EllipseResizeHandle.North, 10, 14, 12, 10, 10, 19)]
        [InlineData((int)EllipseResizeHandle.South, 10, 26, 12, 10, 10, 21)]
        [InlineData((int)EllipseResizeHandle.East, 18, 20, 14, 8, 11, 20)]
        [InlineData((int)EllipseResizeHandle.West, 2, 20, 14, 8, 9, 20)]
        public void Cardinal_Resize_Should_Change_One_Axis_And_Keep_Opposite_Handle_Fixed(int handleValue, double pointX, double pointY, double expectedWidth, double expectedHeight, double expectedCenterX, double expectedCenterY)
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            EllipseMeasurementData result = geometry.Resize((EllipseResizeHandle)handleValue, new Point(pointX, pointY));

            Assert.Equal(expectedWidth, result.Width, 10);
            Assert.Equal(expectedHeight, result.Height, 10);
            Assert.Equal(expectedCenterX, result.Center.X, 10);
            Assert.Equal(expectedCenterY, result.Center.Y, 10);
        }

        [Fact]
        public void Center_Should_Be_Inside_Ellipse()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            Assert.True(geometry.ContainsImagePoint(new Point(10, 20)));
        }

        [Theory]
        [InlineData(double.NaN, 20)]
        [InlineData(double.PositiveInfinity, 20)]
        [InlineData(10, double.NegativeInfinity)]
        public void ContainsImagePoint_Should_Reject_NonFinite_Point(double x, double y)
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            Assert.False(geometry.ContainsImagePoint(new Point(x, y)));
        }

        [Fact]
        public void Create_Should_Expose_Canonical_Geometry()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData(225));

            Assert.Equal(new Point(10, 20), geometry.CenterImage);
            Assert.Equal(12, geometry.Width);
            Assert.Equal(8, geometry.Height);
            Assert.Equal(45, geometry.RotationDegrees);
            Assert.Equal(12, geometry.MajorAxisLength);
            Assert.Equal(8, geometry.MinorAxisLength);
        }

        [Theory]
        [InlineData((int)EllipseResizeHandle.NorthEast, 18, 14, 14, 10, 11, 19)]
        [InlineData((int)EllipseResizeHandle.NorthWest, 2, 14, 14, 10, 9, 19)]
        [InlineData((int)EllipseResizeHandle.SouthEast, 18, 26, 14, 10, 11, 21)]
        [InlineData((int)EllipseResizeHandle.SouthWest, 2, 26, 14, 10, 9, 21)]
        public void Diagonal_Resize_Should_Change_Both_Axes_And_Keep_Opposite_Corner_Fixed(int handleValue, double pointX, double pointY, double expectedWidth, double expectedHeight, double expectedCenterX, double expectedCenterY)
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            EllipseMeasurementData result = geometry.Resize((EllipseResizeHandle)handleValue, new Point(pointX, pointY));

            Assert.Equal(expectedWidth, result.Width, 10);
            Assert.Equal(expectedHeight, result.Height, 10);
            Assert.Equal(expectedCenterX, result.Center.X, 10);
            Assert.Equal(expectedCenterY, result.Center.Y, 10);
        }

        [Fact]
        public void HandleLayout_Should_Detect_All_Resize_Handles_And_Rotation_Handle()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData(30));
            ViewportImageGeometry viewportGeometry = CreateViewportGeometry();
            EllipseHandleLayout handles = EllipseHandleLayout.Create(geometry, viewportGeometry);

            foreach (KeyValuePair<EllipseResizeHandle, Point> handle in handles.ResizeHandles)
            {
                Assert.True(handles.TryHit(handle.Value, 1, out EllipseInteractionMode mode, out EllipseResizeHandle resizeHandle));
                Assert.Equal(EllipseInteractionMode.Resize, mode);
                Assert.Equal(handle.Key, resizeHandle);
            }

            Assert.True(handles.TryHit(handles.RotationHandle, 1, out EllipseInteractionMode rotationMode, out _));
            Assert.Equal(EllipseInteractionMode.Rotate, rotationMode);
        }

        [Theory]
        [InlineData(0, 8, 0)]
        [InlineData(12, 0, 0)]
        [InlineData(double.NaN, 8, 0)]
        [InlineData(12, double.PositiveInfinity, 0)]
        [InlineData(12, 8, double.NegativeInfinity)]
        public void Invalid_Ellipse_Data_Should_Be_Rejected(double width, double height, double rotation)
        {
            EllipseMeasurementData data = CreateData(rotation);
            data.Width = width;
            data.Height = height;

            Assert.ThrowsAny<ArgumentException>(() => EllipseOverlayGeometry.Create(data));
        }

        [Fact]
        public void Local_And_Image_Coordinates_Should_Roundtrip()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData(37));
            Point local = new(3.25, -1.75);

            Point image = geometry.LocalToImage(local);
            Point result = geometry.ImageToLocal(image);

            Assert.Equal(local.X, result.X, 10);
            Assert.Equal(local.Y, result.Y, 10);
        }

        [Fact]
        public void Major_And_Minor_Axis_Should_Not_Depend_On_Axis_Order()
        {
            EllipseMeasurementData data = CreateData();
            data.Width = 6;
            data.Height = 14;

            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(data);

            Assert.Equal(14, geometry.MajorAxisLength);
            Assert.Equal(6, geometry.MinorAxisLength);
        }

        [Fact]
        public void Move_Should_Translate_Center_And_Preserve_Shape()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData(35));

            EllipseMeasurementData result = geometry.Move(new Vector(4, -3));

            Assert.Equal(14, result.Center.X);
            Assert.Equal(17, result.Center.Y);
            Assert.Equal(12, result.Width);
            Assert.Equal(8, result.Height);
            Assert.Equal(35, result.RotationDegrees);
        }

        [Fact]
        public void Point_Inside_Bounding_Rectangle_But_Outside_Ellipse_Should_Be_Rejected()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            Assert.False(geometry.ContainsImagePoint(new Point(15.5, 23.5)));
        }

        [Fact]
        public void Point_Outside_Ellipse_Should_Be_Rejected()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            Assert.False(geometry.ContainsImagePoint(new Point(16.1, 20)));
            Assert.False(geometry.ContainsImagePoint(new Point(10, 24.1)));
        }

        [Fact]
        public void Resize_Should_Clamp_To_Minimum_Dimension()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            EllipseMeasurementData west = geometry.Resize(EllipseResizeHandle.West, new Point(20, 20));
            EllipseMeasurementData north = geometry.Resize(EllipseResizeHandle.North, new Point(10, 30));

            Assert.Equal(EllipseOverlayGeometry.MinimumDimension, west.Width);
            Assert.Equal(EllipseOverlayGeometry.MinimumDimension, north.Height);
        }

        [Fact]
        public void Rotated_Ellipse_Should_Test_In_Local_Coordinates()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData(90));

            Assert.True(geometry.ContainsImagePoint(new Point(10, 26)));
            Assert.False(geometry.ContainsImagePoint(new Point(16, 20)));
        }

        [Fact]
        public void Rotated_Resize_Should_Keep_Opposite_Local_Handle_Fixed()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData(45));
            Point anchoredHandle = geometry.LocalToImage(new Point(-geometry.Width / 2.0, geometry.Height / 2.0));
            Point requestedHandle = geometry.LocalToImage(new Point(8, -6));

            EllipseMeasurementData resized = geometry.Resize(EllipseResizeHandle.NorthEast, requestedHandle);
            EllipseOverlayGeometry resultGeometry = EllipseOverlayGeometry.Create(resized);
            Point resultAnchor = resultGeometry.LocalToImage(new Point(-resized.Width / 2.0, resized.Height / 2.0));

            Assert.Equal(anchoredHandle.X, resultAnchor.X, 10);
            Assert.Equal(anchoredHandle.Y, resultAnchor.Y, 10);
            Assert.Equal(14, resized.Width, 10);
            Assert.Equal(10, resized.Height, 10);
            Assert.Equal(45, resized.RotationDegrees, 10);
        }

        [Fact]
        public void Rotation_Should_Apply_Delta_And_Normalize_Around_Half_Turn()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData(170));

            EllipseMeasurementData result = geometry.Rotate(new Point(1, 0), new Point(0, 1));

            Assert.Equal(80, result.RotationDegrees, 10);
            Assert.Equal(10, result.Center.X);
            Assert.Equal(20, result.Center.Y);
            Assert.Equal(12, result.Width);
            Assert.Equal(8, result.Height);
        }

        [Theory]
        [InlineData(0, 0, 0, 1)]
        [InlineData(0, 1, 0, 0)]
        public void Rotation_Should_Reject_Zero_Length_Vector(double startX, double startY, double currentX, double currentY)
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            Assert.Throws<ArgumentException>(() => geometry.Rotate(new Point(startX, startY), new Point(currentX, currentY)));
        }

        [Fact]
        public void Tolerance_Should_Extend_Ellipse_Hit_Area()
        {
            EllipseOverlayGeometry geometry = EllipseOverlayGeometry.Create(CreateData());

            Assert.False(geometry.ContainsImagePoint(new Point(16.5, 20)));
            Assert.True(geometry.ContainsImagePoint(new Point(16.5, 20), 0.5));
        }

        private static EllipseMeasurementData CreateData(double rotation = 0) => new()
        {
            Center = new Point2D { X = 10, Y = 20 },
            Width = 12,
            Height = 8,
            RotationDegrees = rotation
        };

        private static ViewportImageGeometry CreateViewportGeometry() => new(fitScale: 1.0, zoomFactor: 1.0, offsetX: 0.0, offsetY: 0.0, frameWidth: 100, frameHeight: 100, rotation: ViewportRotation.None, isFlippedHorizontally: false, isFlippedVertically: false);
    }
}