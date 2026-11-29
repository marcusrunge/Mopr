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
