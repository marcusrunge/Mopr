using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Views.Viewports;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Moq;
using System;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class MeasurementOverlayControlTests
    {
        [Fact]
        public void Overlay_Should_Track_Replaced_Collections_And_Render_Angle_Mode_Changes()
        {
            RunOnSta(() =>
            {
                var frame0Key = new ImagingMeasurementInstanceKey("Study", "Series", "1.2.3", 0);
                var frame1Key = new ImagingMeasurementInstanceKey("Study", "Series", "1.2.3", 1);
                var changeService = new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict);
                changeService.Setup(service => service.MarkModified(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()));
                changeService.Setup(service => service.CreateLoadedMeasurement(It.IsAny<Guid>(), It.IsAny<MeasurementType>(), It.IsAny<MeasurementData>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>())).Returns((Guid id, MeasurementType type, MeasurementData data, string? title, string? description, DateTime createdAt, DateTime? modifiedAt) => ViewportMeasurementViewModel.CreateLoaded(id, type, data, title, description, createdAt, modifiedAt));
                var store = new ImagingMeasurementSessionStore(changeService.Object);
                var frame0Angle = CreateAngle();
                var frame1Angle = CreateAngle();
                frame1Angle.AngleMode = AngleMeasurementMode.Reflex;
                store.Load(frame0Key, frame0Angle);
                store.Load(frame1Key, frame1Angle);

                var series = new SeriesInfo("Series", "CT", "Two frames", string.Empty, 2, "Study");
                var resolver = new Mock<IImagingMeasurementInstanceResolver>(MockBehavior.Strict);
                resolver.Setup(service => service.Resolve(series, "image.dcm", 0)).Returns(frame0Key);
                resolver.Setup(service => service.Resolve(series, "image.dcm", 1)).Returns(frame1Key);
                var tile = new ViewportTileViewModel("Viewport", "Viewport", store, resolver.Object);
                var overlay = new MeasurementOverlayControl { Width = 200, Height = 120 };
                overlay.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/MarcusRunge.Mopr.Workbench.Core;component/Themes/WorkbenchTheme.xaml", UriKind.Absolute) });
                overlay.Tile = tile;

                tile.SetImagePositions(series, [new DicomImagePosition("image.dcm", "1.2.3", 0, 2), new DicomImagePosition("image.dcm", "1.2.3", 1, 2)]);
                tile.CurrentDicomFrame = CreateFrame(0);
                Layout(overlay);
                tile.CurrentDicomFrame = CreateFrame(0);

                Assert.Same(frame0Angle, Assert.Single(tile.Measurements));
                Assert.True(frame0Angle.IsComplete);
                Assert.NotNull(tile.CurrentDicomFrame);
                Assert.Equal(200, overlay.ActualWidth);
                Assert.Equal(120, overlay.ActualHeight);
                Assert.True(ViewportImageGeometryCalculator.TryCreate(tile.CurrentDicomFrame, overlay, out var geometry));
                Assert.True(geometry.ContainsImagePoint(frame0Angle.Point1ImageX, frame0Angle.Point1ImageY));
                Assert.True(geometry.ContainsImagePoint(frame0Angle.Point2ImageX!.Value, frame0Angle.Point2ImageY!.Value));
                var innerPath = GetAnglePath(overlay);
                var innerArc = Assert.IsType<ArcSegment>(Assert.Single(Assert.IsType<PathGeometry>(innerPath.Data).Figures).Segments[0]);
                Assert.False(innerArc.IsLargeArc);
                Assert.Equal(frame0Angle.LabelText, GetLabelText(overlay));
                Assert.Equal(121.3, frame0Angle.AngleDegrees!.Value, 1);
                Assert.Same(overlay.FindResource("MeasurementInnerAngleBrush"), innerPath.Stroke);
                Assert.Same(innerPath.Stroke, Assert.Single(overlay.Children.OfType<Border>()).BorderBrush);
                Assert.All(overlay.Children.OfType<Line>(), line => Assert.Same(innerPath.Stroke, line.Stroke));
                Assert.All(overlay.Children.OfType<Ellipse>(), marker => Assert.Same(innerPath.Stroke, marker.Stroke));

                frame0Angle.AngleMode = AngleMeasurementMode.Reflex;

                var reflexPath = GetAnglePath(overlay);
                var reflexArc = Assert.IsType<ArcSegment>(Assert.Single(Assert.IsType<PathGeometry>(reflexPath.Data).Figures).Segments[0]);
                Assert.NotSame(innerPath, reflexPath);
                Assert.True(reflexArc.IsLargeArc);
                Assert.NotEqual(innerArc.SweepDirection, reflexArc.SweepDirection);
                Assert.Equal(frame0Angle.LabelText, GetLabelText(overlay));
                Assert.Equal(238.7, frame0Angle.AngleDegrees!.Value, 1);
                Assert.Same(overlay.FindResource("MeasurementReflexAngleBrush"), reflexPath.Stroke);
                Assert.Same(reflexPath.Stroke, Assert.Single(overlay.Children.OfType<Border>()).BorderBrush);
                Assert.All(overlay.Children.OfType<Line>(), line => Assert.Same(reflexPath.Stroke, line.Stroke));
                Assert.All(overlay.Children.OfType<Ellipse>(), marker => Assert.Same(reflexPath.Stroke, marker.Stroke));

                tile.SetSlice(2);
                tile.CurrentDicomFrame = CreateFrame(1);
                Layout(overlay);
                var frame1Path = GetAnglePath(overlay);
                Assert.Equal(frame1Angle.LabelText, GetLabelText(overlay));

                frame0Angle.AngleMode = AngleMeasurementMode.Inner;
                Assert.Same(frame1Path, GetAnglePath(overlay));

                tile.CurrentDicomFrame = CreateFrame(1);
                tile.CurrentDicomFrame = CreateFrame(1);
                frame1Angle.AngleMode = AngleMeasurementMode.Inner;
                var frame1InnerPath = GetAnglePath(overlay);
                Assert.NotSame(frame1Path, frame1InnerPath);
                Assert.Equal(frame1Angle.LabelText, GetLabelText(overlay));
                Assert.Same(overlay.FindResource("MeasurementInnerAngleBrush"), frame1InnerPath.Stroke);
                changeService.Verify(service => service.MarkModified(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()), Times.Exactly(3));
                changeService.Verify(service => service.CreateLoadedMeasurement(It.IsAny<Guid>(), It.IsAny<MeasurementType>(), It.IsAny<MeasurementData>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>()), Times.Exactly(3));
                changeService.VerifyNoOtherCalls();
            });
        }

        [Fact]
        public void Draft_Angle_Should_Render_Committed_Arm_Without_Preview_After_Second_Measurement_Point()
        {
            RunOnSta(() =>
            {
                var instanceKey = new ImagingMeasurementInstanceKey("Study", "Series", "1.2.3", 0);
                var measurements = new System.Collections.ObjectModel.ObservableCollection<ViewportMeasurementViewModel>();
                var store = new Mock<IImagingMeasurementSessionStore>(MockBehavior.Strict);
                store.Setup(service => service.GetMeasurements(instanceKey)).Returns(measurements);
                store.Setup(service => service.Create(instanceKey, It.IsAny<ViewportMeasurementViewModel>())).Callback<ImagingMeasurementInstanceKey, ViewportMeasurementViewModel>((_, measurement) => measurements.Add(measurement));
                var series = new SeriesInfo("Series", "CT", "Two angles", string.Empty, 1, "Study");
                var resolver = new Mock<IImagingMeasurementInstanceResolver>(MockBehavior.Strict);
                resolver.Setup(service => service.Resolve(series, "image.dcm", 0)).Returns(instanceKey);
                var tile = new ViewportTileViewModel("Viewport", "Viewport", store.Object, resolver.Object);
                var overlay = new MeasurementOverlayControl { Width = 200, Height = 120 };
                overlay.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/MarcusRunge.Mopr.Workbench.Core;component/Themes/WorkbenchTheme.xaml", UriKind.Absolute) });
                overlay.Tile = tile;
                tile.SetImagePositions(series, [new DicomImagePosition("image.dcm", "1.2.3", 0, 1)]);
                tile.CurrentDicomFrame = CreateFrame(0);
                Layout(overlay);
                tile.SetActiveMeasurementType(MeasurementType.Angle);
                tile.BeginOrCompleteMeasurement(10, 20);
                tile.BeginOrCompleteMeasurement(20, 20);
                tile.BeginOrCompleteMeasurement(20, 10);
                Assert.Single(measurements);

                tile.BeginOrCompleteMeasurement(40, 40);
                var draft = Assert.IsType<ViewportMeasurementViewModel>(tile.ActiveMeasurementDraft);
                Assert.Equal(2, overlay.Children.OfType<Line>().Count());
                Assert.Equal(4, overlay.Children.OfType<Ellipse>().Count());
                tile.UpdateMeasurementDraft(50, 40);
                Assert.Single(overlay.Children.OfType<Line>(), line => line.StrokeDashArray is { Count: > 0 });
                Assert.Equal(5, overlay.Children.OfType<Ellipse>().Count());
                AssertLineBetween(overlay, new Point2D { X = 40, Y = 40 }, new Point2D { X = 50, Y = 40 }, isDashed: true);

                tile.BeginOrCompleteMeasurement(50, 40);
                Assert.Same(draft, tile.ActiveMeasurementDraft);
                Assert.False(draft.IsComplete);
                Assert.Equal(50, draft.VertexImageX);
                Assert.Equal(40, draft.VertexImageY);
                Assert.Null(draft.PreviewPointImageX);
                Assert.Null(draft.PreviewPointImageY);
                Assert.Equal(3, overlay.Children.OfType<Line>().Count());
                Assert.DoesNotContain(overlay.Children.OfType<Line>(), line => line.StrokeDashArray is { Count: > 0 });
                Assert.Equal(5, overlay.Children.OfType<Ellipse>().Count());
                Assert.Single(overlay.Children.OfType<System.Windows.Shapes.Path>());
                Assert.Single(overlay.Children.OfType<Border>());
                AssertLineBetween(overlay, new Point2D { X = 40, Y = 40 }, new Point2D { X = 50, Y = 40 }, isDashed: false);

                tile.UpdateMeasurementDraft(50, 30);
                Assert.Equal(4, overlay.Children.OfType<Line>().Count());
                Assert.Single(overlay.Children.OfType<Line>(), line => line.StrokeDashArray is { Count: > 0 });
                Assert.Equal(6, overlay.Children.OfType<Ellipse>().Count());
                Assert.Equal(2, overlay.Children.OfType<System.Windows.Shapes.Path>().Count());
                Assert.Equal(2, overlay.Children.OfType<Border>().Count());
                AssertLineBetween(overlay, new Point2D { X = 40, Y = 40 }, new Point2D { X = 50, Y = 40 }, isDashed: false);
                AssertLineBetween(overlay, new Point2D { X = 50, Y = 40 }, new Point2D { X = 50, Y = 30 }, isDashed: true);

                tile.BeginOrCompleteMeasurement(50, 30);
                Assert.Null(tile.ActiveMeasurementDraft);
                Assert.Equal(2, measurements.Count);
                Assert.Equal(4, overlay.Children.OfType<Line>().Count());
                Assert.DoesNotContain(overlay.Children.OfType<Line>(), line => line.StrokeDashArray is { Count: > 0 });
                Assert.Equal(6, overlay.Children.OfType<Ellipse>().Count());
                Assert.Equal(2, overlay.Children.OfType<System.Windows.Shapes.Path>().Count());
                Assert.Equal(2, overlay.Children.OfType<Border>().Count());
                store.Verify(service => service.GetMeasurements(instanceKey), Times.Once);
                store.Verify(service => service.Create(instanceKey, It.IsAny<ViewportMeasurementViewModel>()), Times.Exactly(2));
                store.VerifyNoOtherCalls();
                resolver.VerifyAll();
            });
        }

        private static void AssertLineBetween(MeasurementOverlayControl overlay, Point2D imageStart, Point2D imageEnd, bool isDashed)
        {
            Assert.True(ViewportImageGeometryCalculator.TryCreate(overlay.Tile?.CurrentDicomFrame, overlay, overlay.Tile?.ZoomFactor ?? ViewportImageGeometryCalculator.DefaultZoomFactor, overlay.Tile?.PanOffsetX ?? 0, overlay.Tile?.PanOffsetY ?? 0, overlay.Tile?.Rotation ?? ViewportRotation.None, overlay.Tile?.IsFlippedHorizontally ?? false, overlay.Tile?.IsFlippedVertically ?? false, out var geometry));
            Point start = geometry.ImagePointToHostPoint(imageStart.X, imageStart.Y);
            Point end = geometry.ImagePointToHostPoint(imageEnd.X, imageEnd.Y);
            Assert.Contains(overlay.Children.OfType<Line>(), line => (Math.Abs(line.X1 - start.X) < 0.001 && Math.Abs(line.Y1 - start.Y) < 0.001 && Math.Abs(line.X2 - end.X) < 0.001 && Math.Abs(line.Y2 - end.Y) < 0.001 || Math.Abs(line.X1 - end.X) < 0.001 && Math.Abs(line.Y1 - end.Y) < 0.001 && Math.Abs(line.X2 - start.X) < 0.001 && Math.Abs(line.Y2 - start.Y) < 0.001) && (line.StrokeDashArray is { Count: > 0 }) == isDashed);
        }

        private static ViewportMeasurementViewModel CreateAngle()
        {
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = 90, Y = 50 });
            measurement.SetVertex(new Point2D { X = 50, Y = 50 });
            measurement.Complete(50 + 40 * Math.Cos(121.3 * Math.PI / 180.0), 50 + 40 * Math.Sin(121.3 * Math.PI / 180.0));
            return measurement;
        }

        private static DicomImageFrame CreateFrame(int frameIndex) => new("image.dcm", "1.2.3", frameIndex, 2, 100, 100, new double[10_000], null, null, "MONOCHROME2", "CT");

        private static System.Windows.Shapes.Path GetAnglePath(MeasurementOverlayControl overlay) => Assert.Single(overlay.Children.OfType<System.Windows.Shapes.Path>());

        private static string GetLabelText(MeasurementOverlayControl overlay) => Assert.IsType<TextBlock>(Assert.Single(overlay.Children.OfType<Border>()).Child).Text;

        private static void Layout(MeasurementOverlayControl overlay)
        {
            overlay.Measure(new Size(200, 120));
            overlay.Arrange(new Rect(0, 0, 200, 120));
        }

        private static void RunOnSta(Action action)
        {
            Exception? exception = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception error)
                {
                    exception = error;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (exception != null) ExceptionDispatchInfo.Capture(exception).Throw();
        }
    }
}
