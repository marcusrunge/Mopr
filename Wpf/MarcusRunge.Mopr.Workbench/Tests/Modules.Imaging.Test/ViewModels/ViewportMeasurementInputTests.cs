using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Moq;
using System;
using System.Collections.ObjectModel;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class ViewportMeasurementInputTests
    {
        [Fact]
        public void Angle_Preview_Should_Show_Point_Marker_And_Only_Valid_Angle_Text()
        {
            var context = new TestContext();
            context.Tile.SetActiveMeasurementType(MeasurementType.Angle);
            context.Tile.BeginOrCompleteMeasurement(10, 20);
            context.Tile.UpdateMeasurementDraft(30, 20);
            ViewportMeasurementViewModel draft = Assert.IsType<ViewportMeasurementViewModel>(context.Tile.ActiveMeasurementDraft);
            Assert.Equal(30, draft.PreviewPointImageX);
            Assert.Null(draft.PreviewAngleDegrees);
            Assert.Empty(draft.PreviewLabelText);

            context.Tile.BeginOrCompleteMeasurement(20, 20);
            Assert.Null(draft.PreviewPointImageX);
            context.Tile.UpdateMeasurementDraft(20, 10);
            Assert.Equal(90, draft.PreviewAngleDegrees);
            Assert.Equal(90, draft.AngleDegrees ?? draft.PreviewAngleDegrees);
            Assert.Contains("90", context.Tile.MeasurementDisplayText);

            context.Tile.UpdateMeasurementDraft(20, 20);
            Assert.Null(draft.PreviewAngleDegrees);
            Assert.Empty(draft.PreviewLabelText);
        }

        [Fact]
        public void Angle_Should_Complete_After_Three_Clicks_And_Persist_Ordered_Points()
        {
            var context = new TestContext();
            context.Tile.SetActiveMeasurementType(MeasurementType.Angle);

            context.Tile.BeginOrCompleteMeasurement(10, 20);
            ViewportMeasurementViewModel draft = Assert.IsType<ViewportMeasurementViewModel>(context.Tile.ActiveMeasurementDraft);
            Assert.Equal(10, draft.Point1ImageX);
            Assert.Equal(20, draft.Point1ImageY);
            Assert.Empty(context.Measurements);

            context.Tile.BeginOrCompleteMeasurement(20, 20);
            Assert.Equal(20, draft.VertexImageX);
            Assert.Equal(20, draft.VertexImageY);
            Assert.False(draft.IsComplete);
            Assert.Empty(context.Measurements);

            context.Tile.BeginOrCompleteMeasurement(20, 10);
            ViewportMeasurementViewModel completed = Assert.Single(context.Measurements);
            AngleMeasurementData data = Assert.IsType<AngleMeasurementData>(completed.ToChangeData().Data);
            Assert.Equal(MeasurementType.Angle, completed.MeasurementType);
            Assert.Equal(10, data.Point1.X);
            Assert.Equal(20, data.Point1.Y);
            Assert.Equal(20, data.Vertex.X);
            Assert.Equal(20, data.Vertex.Y);
            Assert.Equal(20, data.Point2.X);
            Assert.Equal(10, data.Point2.Y);
            Assert.Equal(90, completed.AngleDegrees);
            Assert.Null(context.Tile.ActiveMeasurementDraft);
        }

        [Fact]
        public void Changing_Measurement_Type_Should_Discard_Incomplete_Draft()
        {
            var context = new TestContext();
            context.Tile.BeginOrCompleteMeasurement(1, 2);
            context.Tile.SetActiveMeasurementType(MeasurementType.Angle);
            Assert.Null(context.Tile.ActiveMeasurementDraft);
            context.Tile.BeginOrCompleteMeasurement(3, 4);
            context.Tile.BeginOrCompleteMeasurement(5, 6);
            context.Tile.SetActiveMeasurementType(MeasurementType.Length);
            Assert.Null(context.Tile.ActiveMeasurementDraft);
            Assert.Empty(context.Measurements);
        }

        [Fact]
        public void Changing_Tool_Should_Discard_Incomplete_Draft()
        {
            var context = new TestContext();
            context.Tile.SetActiveTool(ImagingTool.Measure);
            context.Tile.BeginOrCompleteMeasurement(1, 2);
            context.Tile.SetActiveTool(ImagingTool.Pan);
            Assert.Null(context.Tile.ActiveMeasurementDraft);
        }

        [Fact]
        public void Completed_Polygon_Should_Calculate_Statistics_From_Current_Frame()
        {
            var context = new TestContext();
            context.Tile.CurrentDicomFrame = new DicomImageFrame("instance.dcm", "1.2.3.4.5", 0, 1, 2, 2, [1, 2, 3, 4], null, null, "MONOCHROME2", "CT");
            context.Tile.SetActiveMeasurementType(MeasurementType.Polygon);
            context.Tile.BeginOrCompleteMeasurement(0, 0);
            context.Tile.BeginOrCompleteMeasurement(2, 0);
            context.Tile.BeginOrCompleteMeasurement(0, 2);

            Assert.True(context.Tile.CompletePolygonMeasurement());

            ViewportMeasurementViewModel measurement = Assert.Single(context.Measurements);
            Assert.True(measurement.IsComplete);
            Assert.Null(context.Tile.ActiveMeasurementDraft);
            Assert.Same(measurement, context.Tile.SelectedMeasurement);

            PolygonMeasurementData polygon = Assert.IsType<PolygonMeasurementData>(measurement.ToChangeData().Data);
            Assert.Equal(3, polygon.Points.Count);

            // The triangle contains one pixel center and two additional pixel centers on its boundary.
            Assert.Equal(3, measurement.PolygonPixelCount);
            Assert.Equal(2, measurement.PolygonArea, 10);
            Assert.Equal(4 + Math.Sqrt(8), measurement.PolygonPerimeter, 10);
            Assert.Equal(1, measurement.PolygonMinimum);
            Assert.Equal(3, measurement.PolygonMaximum);
            Assert.Equal(2, measurement.PolygonAverage);

            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), measurement), Times.Once);
        }

        [Fact]
        public void Degenerate_Third_Point_Should_Keep_Angle_Draft_Incomplete()
        {
            var context = new TestContext();
            context.Tile.SetActiveMeasurementType(MeasurementType.Angle);
            context.Tile.BeginOrCompleteMeasurement(10, 20);
            context.Tile.BeginOrCompleteMeasurement(20, 20);
            context.Tile.BeginOrCompleteMeasurement(20, 20);

            Assert.Empty(context.Measurements);
            Assert.NotNull(context.Tile.ActiveMeasurementDraft);
            Assert.False(context.Tile.ActiveMeasurementDraft!.IsComplete);
            Assert.Null(context.Tile.ActiveMeasurementDraft.AngleDegrees);
            Assert.Empty(context.Tile.ActiveMeasurementDraft.LabelText);
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Never);
        }

        [Theory]
        [InlineData(10, 20, 30, 50, 20, 35, 20, 30)]
        [InlineData(30, 50, 10, 20, 20, 35, 20, 30)]
        public void Ellipse_Should_Create_Draft_Preview_And_Complete_Exactly_Once_In_Either_Drag_Direction(double startX, double startY, double endX, double endY, double centerX, double centerY, double width, double height)
        {
            var context = new TestContext();
            context.Tile.SetActiveMeasurementType(MeasurementType.Ellipse);
            context.Tile.BeginOrCompleteMeasurement(startX, startY);
            ViewportMeasurementViewModel draft = Assert.IsType<ViewportMeasurementViewModel>(context.Tile.ActiveMeasurementDraft);
            context.Tile.UpdateMeasurementDraft(endX, endY);

            Assert.False(draft.IsComplete);
            Assert.True(draft.IsDraft);
            Assert.Null(draft.EllipseData);
            Assert.Equal(endX, draft.PreviewPointImageX);
            Assert.Equal(endY, draft.PreviewPointImageY);
            Assert.Empty(context.Measurements);
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Never);

            context.Tile.BeginOrCompleteMeasurement(endX, endY);

            EllipseMeasurementData ellipse = Assert.IsType<EllipseMeasurementData>(draft.EllipseData);
            Assert.True(draft.IsComplete);
            Assert.False(draft.IsDraft);
            Assert.Equal(centerX, ellipse.Center.X);
            Assert.Equal(centerY, ellipse.Center.Y);
            Assert.Equal(width, ellipse.Width);
            Assert.Equal(height, ellipse.Height);
            Assert.Equal(0, ellipse.RotationDegrees);
            Assert.Single(context.Measurements);
            Assert.Null(context.Tile.ActiveMeasurementDraft);
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), draft), Times.Once);
        }

        [Theory]
        [InlineData(0, 5)]
        [InlineData(5, 0)]
        public void Ellipse_With_Zero_Width_Or_Height_Should_Keep_Draft_Without_Created_Change(double deltaX, double deltaY)
        {
            var context = new TestContext();
            context.Tile.SetActiveMeasurementType(MeasurementType.Ellipse);
            context.Tile.BeginOrCompleteMeasurement(10, 20);
            ViewportMeasurementViewModel draft = Assert.IsType<ViewportMeasurementViewModel>(context.Tile.ActiveMeasurementDraft);
            context.Tile.UpdateMeasurementDraft(10 + deltaX, 20 + deltaY);
            context.Tile.BeginOrCompleteMeasurement(10 + deltaX, 20 + deltaY);

            Assert.Same(draft, context.Tile.ActiveMeasurementDraft);
            Assert.False(draft.IsComplete);
            Assert.Null(draft.EllipseData);
            Assert.Empty(context.Measurements);
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Never);

            context.Tile.BeginOrCompleteMeasurement(11, 21);

            Assert.True(draft.IsComplete);
            Assert.Single(context.Measurements);
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Once);
        }

        [Fact]
        public void Rectangle_Should_Create_Draft_Preview_And_Complete_Exactly_Once_In_Either_Drag_Direction()
        {
            var context = new TestContext();
            context.Tile.SetActiveMeasurementType(MeasurementType.Rectangle);
            context.Tile.BeginOrCompleteMeasurement(10, 20);
            ViewportMeasurementViewModel firstDraft = Assert.IsType<ViewportMeasurementViewModel>(context.Tile.ActiveMeasurementDraft);

            Assert.Equal(MeasurementType.Rectangle, firstDraft.MeasurementType);
            Assert.False(firstDraft.IsComplete);
            Assert.Null(firstDraft.RectangleData);
            Assert.Throws<InvalidOperationException>(() => firstDraft.ToChangeData());
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Never);

            context.Tile.UpdateMeasurementDraft(30, 40);

            Assert.Equal(30, firstDraft.PreviewPointImageX);
            Assert.Equal(40, firstDraft.PreviewPointImageY);
            Assert.True(firstDraft.TryGetPreviewRectangleData(out RectangleMeasurementData? firstPreview));
            Assert.Equal(20, firstPreview!.Center.X);
            Assert.Equal(30, firstPreview.Center.Y);
            Assert.Equal(20, firstPreview.Width);
            Assert.Equal(20, firstPreview.Height);
            Assert.Null(firstDraft.RectangleData);
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Never);

            context.Tile.BeginOrCompleteMeasurement(30, 40);

            ViewportMeasurementViewModel firstCompleted = Assert.Single(context.Measurements);
            RectangleMeasurementData firstData = Assert.IsType<RectangleMeasurementData>(firstCompleted.ToChangeData().Data);

            Assert.Same(firstCompleted, context.Tile.SelectedMeasurement);
            Assert.True(firstCompleted.IsSelected);
            Assert.True(firstCompleted.IsComplete);
            Assert.Equal(20, firstData.Center.X);
            Assert.Equal(30, firstData.Center.Y);
            Assert.Equal(20, firstData.Width);
            Assert.Equal(20, firstData.Height);
            Assert.Null(context.Tile.ActiveMeasurementDraft);

            context.Tile.BeginOrCompleteMeasurement(50, 60);
            ViewportMeasurementViewModel reverseDraft = Assert.IsType<ViewportMeasurementViewModel>(context.Tile.ActiveMeasurementDraft);
            context.Tile.UpdateMeasurementDraft(40, 45);

            Assert.True(reverseDraft.TryGetPreviewRectangleData(out RectangleMeasurementData? reversePreview));
            Assert.Equal(45, reversePreview!.Center.X);
            Assert.Equal(52.5, reversePreview.Center.Y);
            Assert.Equal(10, reversePreview.Width);
            Assert.Equal(15, reversePreview.Height);

            context.Tile.BeginOrCompleteMeasurement(40, 45);

            Assert.Equal(2, context.Measurements.Count);

            ViewportMeasurementViewModel reverseCompleted = context.Tile.SelectedMeasurement!;
            RectangleMeasurementData reverseData = Assert.IsType<RectangleMeasurementData>(reverseCompleted.ToChangeData().Data);

            Assert.Equal(45, reverseData.Center.X);
            Assert.Equal(52.5, reverseData.Center.Y);
            Assert.Equal(10, reverseData.Width);
            Assert.Equal(15, reverseData.Height);
            Assert.Same(reverseCompleted, context.Tile.SelectedMeasurement);
            Assert.Null(context.Tile.ActiveMeasurementDraft);
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Exactly(2));
        }

        [Theory]
        [InlineData(0, 5)]
        [InlineData(5, 0)]
        public void Rectangle_With_Zero_Width_Or_Height_Should_Keep_Draft_Without_Created_Change(double deltaX, double deltaY)
        {
            var context = new TestContext();
            context.Tile.SetActiveMeasurementType(MeasurementType.Rectangle);
            context.Tile.BeginOrCompleteMeasurement(10, 20);
            ViewportMeasurementViewModel draft = Assert.IsType<ViewportMeasurementViewModel>(context.Tile.ActiveMeasurementDraft);
            context.Tile.UpdateMeasurementDraft(10 + deltaX, 20 + deltaY);
            context.Tile.BeginOrCompleteMeasurement(10 + deltaX, 20 + deltaY);

            Assert.Same(draft, context.Tile.ActiveMeasurementDraft);
            Assert.False(draft.IsComplete);
            Assert.Null(draft.RectangleData);
            Assert.Empty(context.Measurements);
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Never);

            context.Tile.BeginOrCompleteMeasurement(11, 21);

            Assert.True(draft.IsComplete);
            Assert.Single(context.Measurements);
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Once);
        }

        [Fact]
        public void Two_Consecutive_Angles_Should_Set_Second_Vertex_Immediately_And_Use_It_For_Preview()
        {
            var context = new TestContext();
            context.Tile.SetActiveMeasurementType(MeasurementType.Angle);
            context.Tile.BeginOrCompleteMeasurement(10, 20);
            context.Tile.BeginOrCompleteMeasurement(20, 20);
            context.Tile.BeginOrCompleteMeasurement(20, 10);

            Assert.Single(context.Measurements);

            context.Tile.BeginOrCompleteMeasurement(40, 40);
            ViewportMeasurementViewModel draft = Assert.IsType<ViewportMeasurementViewModel>(context.Tile.ActiveMeasurementDraft);

            Assert.Null(draft.VertexImageX);

            context.Tile.UpdateMeasurementDraft(50, 40);

            Assert.Equal(50, draft.PreviewPointImageX);
            Assert.Equal(40, draft.PreviewPointImageY);

            context.Tile.BeginOrCompleteMeasurement(50, 40);

            Assert.Same(draft, context.Tile.ActiveMeasurementDraft);
            Assert.False(draft.IsComplete);
            Assert.Equal(50, draft.VertexImageX);
            Assert.Equal(40, draft.VertexImageY);
            Assert.Null(draft.PreviewPointImageX);
            Assert.Null(draft.PreviewPointImageY);
            Assert.Single(context.Measurements);

            context.Tile.UpdateMeasurementDraft(50, 30);

            Assert.Equal(50, draft.VertexImageX);
            Assert.Equal(40, draft.VertexImageY);
            Assert.Equal(50, draft.PreviewPointImageX);
            Assert.Equal(30, draft.PreviewPointImageY);
            Assert.Equal(90, draft.PreviewAngleDegrees);

            context.Tile.BeginOrCompleteMeasurement(50, 30);

            Assert.Null(context.Tile.ActiveMeasurementDraft);
            Assert.Equal(2, context.Measurements.Count);
            Assert.All(context.Measurements, measurement => Assert.True(measurement.IsComplete));
            context.Store.Verify(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Exactly(2));
        }

        private sealed class TestContext
        {
            private static readonly ImagingMeasurementInstanceKey InstanceKey = new("1.2.3", "1.2.3.4", "1.2.3.4.5");

            internal TestContext()
            {
                Store = new Mock<IImagingMeasurementSessionStore>(MockBehavior.Strict);
                Store.Setup(store => store.GetMeasurements(It.IsAny<ImagingMeasurementInstanceKey>())).Returns(Measurements);
                Store.Setup(store => store.Create(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>())).Callback<ImagingMeasurementInstanceKey, ViewportMeasurementViewModel>((_, measurement) => Measurements.Add(measurement));

                var resolver = new Mock<IImagingMeasurementInstanceResolver>();
                var series = new SeriesInfo("1.2.3.4", "CT", "Series", string.Empty, 1, "1.2.3");

                resolver.Setup(value => value.Resolve(series, "instance.dcm", 0)).Returns(InstanceKey);

                Tile = new ViewportTileViewModel("Viewport", "Viewport", Store.Object, resolver.Object);
                Tile.SetSeries(series, ["instance.dcm"]);
            }

            internal ObservableCollection<ViewportMeasurementViewModel> Measurements { get; } = [];
            internal Mock<IImagingMeasurementSessionStore> Store { get; }
            internal ViewportTileViewModel Tile { get; }
        }
    }
}