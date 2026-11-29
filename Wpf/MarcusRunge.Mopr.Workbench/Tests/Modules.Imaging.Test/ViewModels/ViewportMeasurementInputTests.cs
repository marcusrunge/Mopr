using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Moq;
using System.Collections.ObjectModel;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class ViewportMeasurementInputTests
    {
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
