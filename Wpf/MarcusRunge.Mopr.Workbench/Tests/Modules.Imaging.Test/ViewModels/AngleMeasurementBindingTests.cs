using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System.Windows;
using System.Windows.Media;
using Moq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class AngleMeasurementBindingTests
    {
        [Fact]
        public void Frame_12_Angle_Should_Be_Isolated_From_Frame_13_And_Restored_On_Return()
        {
            var changeService = new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict);
            var store = new ImagingMeasurementSessionStore(changeService.Object);
            ImagingMeasurementInstanceKey frame12Key = new("Study", "Series", "1.2.3", 12);
            ImagingMeasurementInstanceKey frame13Key = new("Study", "Series", "1.2.3", 13);
            ViewportMeasurementViewModel angle = CreateAngle();
            angle.AngleMode = AngleMeasurementMode.Reflex;
            store.Load(frame12Key, angle);
            var tile = CreateTile("Viewport", store, frame12Key, frame13Key);

            tile.SetSlice(1);
            Assert.Same(angle, Assert.Single(tile.Measurements));
            Assert.Equal(AngleMeasurementMode.Reflex, Assert.Single(tile.Measurements).AngleMode);
            tile.SetSlice(2);
            Assert.Empty(tile.Measurements);
            tile.SetSlice(1);
            Assert.Same(angle, Assert.Single(tile.Measurements));
            Assert.Equal(AngleMeasurementMode.Reflex, Assert.Single(tile.Measurements).AngleMode);
            changeService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Same_Instance_And_Frame_Should_Expose_One_Angle_Collection_Without_Created_Change()
        {
            var changeService = new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict);
            var store = new ImagingMeasurementSessionStore(changeService.Object);
            ImagingMeasurementInstanceKey sharedKey = new("Study", "Series", "1.2.3", 12);
            ImagingMeasurementInstanceKey incompatibleKey = new("Study", "Series", "1.2.3", 13);
            var first = CreateTile("First", store, sharedKey, incompatibleKey);
            var second = CreateTile("Second", store, sharedKey, incompatibleKey);
            ViewportMeasurementViewModel angle = CreateAngle();
            store.Load(sharedKey, angle);

            Assert.Same(first.Measurements, second.Measurements);
            Assert.Same(angle, Assert.Single(first.Measurements));
            Assert.Same(angle, Assert.Single(second.Measurements));
            Assert.Empty(store.GetMeasurements(incompatibleKey));
            changeService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Reflex_Arc_Should_Distinguish_60_From_300_Degrees_And_Handle_Full_Turn()
        {
            var vertex = new Point(100, 100);
            var point1 = new Point(140, 100);
            var point2 = new Point(120, 100 + 40 * Math.Sin(Math.PI / 3));

            Assert.True(AngleOverlayGeometry.TryCreate(point1, vertex, point2, AngleMeasurementMode.Inner, out var innerArc));
            Assert.True(AngleOverlayGeometry.TryCreate(point1, vertex, point2, AngleMeasurementMode.Reflex, out var reflexArc));
            Assert.Equal(60.0, innerArc.SweepDegrees, 8);
            Assert.Equal(-300.0, reflexArc.SweepDegrees, 8);
            Assert.False(Assert.IsType<ArcSegment>(Assert.Single(innerArc.Geometry.Figures).Segments[0]).IsLargeArc);
            Assert.True(Assert.IsType<ArcSegment>(Assert.Single(reflexArc.Geometry.Figures).Segments[0]).IsLargeArc);
            Assert.True(AngleOverlayGeometry.TryCreate(point1, vertex, point1, AngleMeasurementMode.Reflex, out var fullTurn));
            Assert.Equal(360.0, Math.Abs(fullTurn.SweepDegrees), 8);
            Assert.Equal(2, Assert.Single(fullTurn.Geometry.Figures).Segments.Count);
            Assert.False(AngleOverlayGeometry.TryCreate(vertex, vertex, point2, AngleMeasurementMode.Reflex, out _));
        }

        [Theory]
        [InlineData(2.0, 17.0, -9.0, 0, false, false)]
        [InlineData(1.0, 0.0, 0.0, 90, false, false)]
        [InlineData(1.0, 0.0, 0.0, 180, false, false)]
        [InlineData(1.0, 0.0, 0.0, 270, false, false)]
        [InlineData(1.0, 0.0, 0.0, 0, true, false)]
        [InlineData(1.0, 0.0, 0.0, 0, false, true)]
        [InlineData(1.5, 23.0, -11.0, 90, true, true)]
        public void Angle_Image_Points_Should_Map_Through_Canonical_Geometry_Without_Changing_Data(double zoom, double panX, double panY, int rotation, bool flipHorizontal, bool flipVertical)
        {
            ViewportMeasurementViewModel measurement = CreateAngle();
            measurement.AngleMode = AngleMeasurementMode.Reflex;
            AngleMeasurementData original = Assert.IsType<AngleMeasurementData>(measurement.ToChangeData().Data);
            var geometry = new ViewportImageGeometry(0.75, zoom, 80 + panX, 45 + panY, 100, 80, (ViewportRotation)rotation, flipHorizontal, flipVertical);
            Point2D[] imagePoints = [original.Point1, original.Vertex, original.Point2];

            foreach (Point2D imagePoint in imagePoints)
            {
                var hostPoint = geometry.ImagePointToHostPoint(imagePoint.X, imagePoint.Y);
                var roundTrip = geometry.HostPointToImagePoint(hostPoint);
                Assert.True(double.IsFinite(hostPoint.X) && double.IsFinite(hostPoint.Y));
                Assert.Equal(imagePoint.X, roundTrip.X, precision: 10);
                Assert.Equal(imagePoint.Y, roundTrip.Y, precision: 10);
            }

            Point hostPoint1 = geometry.ImagePointToHostPoint(original.Point1.X, original.Point1.Y);
            Point hostVertex = geometry.ImagePointToHostPoint(original.Vertex.X, original.Vertex.Y);
            Point hostPoint2 = geometry.ImagePointToHostPoint(original.Point2.X, original.Point2.Y);
            Assert.True(AngleOverlayGeometry.TryCreate(hostPoint1, hostVertex, hostPoint2, measurement.AngleMode, out var arc));
            Assert.Equal(measurement.AngleDegrees!.Value, Math.Abs(arc.SweepDegrees), 8);
            Assert.True(Assert.IsType<ArcSegment>(Assert.Single(arc.Geometry.Figures).Segments[0]).IsLargeArc);
            Assert.True((arc.LabelPosition - hostVertex).Length > 24.0);

            AngleMeasurementData afterTransform = Assert.IsType<AngleMeasurementData>(measurement.ToChangeData().Data);
            Assert.Equal(AngleMeasurementMode.Reflex, afterTransform.AngleMode);
            Assert.Equal(original.Point1.X, afterTransform.Point1.X);
            Assert.Equal(original.Vertex.Y, afterTransform.Vertex.Y);
            Assert.Equal(original.Point2.X, afterTransform.Point2.X);
        }

        private static ViewportTileViewModel CreateTile(string id, ImagingMeasurementSessionStore store, ImagingMeasurementInstanceKey frame12Key, ImagingMeasurementInstanceKey frame13Key)
        {
            SeriesInfo series = new("Series", "US", "Multi-frame", string.Empty, 1, "Study");
            var resolver = new Mock<IImagingMeasurementInstanceResolver>(MockBehavior.Strict);
            resolver.Setup(service => service.Resolve(series, "multi-frame.dcm", 12)).Returns(frame12Key);
            resolver.Setup(service => service.Resolve(series, "multi-frame.dcm", 13)).Returns(frame13Key);
            var tile = new ViewportTileViewModel(id, id, store, resolver.Object);
            tile.SetImagePositions(series, [new DicomImagePosition("multi-frame.dcm", "1.2.3", 12, 14), new DicomImagePosition("multi-frame.dcm", "1.2.3", 13, 14)]);
            return tile;
        }

        private static ViewportMeasurementViewModel CreateAngle()
        {
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = 10, Y = 20 });
            measurement.SetVertex(new Point2D { X = 50, Y = 30 });
            measurement.Complete(20, 70);
            return measurement;
        }
    }
}
