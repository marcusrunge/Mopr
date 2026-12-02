using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class PolygonMeasurementCreationTests
    {
        [Fact]
        public void Polygon_State_Should_Remain_Incomplete_Until_Explicit_Completion()
        {
            var state = new ViewportMeasurementState(MeasurementType.Polygon);
            Assert.True(state.TrySetNextPoint(0, 0));
            Assert.True(state.TrySetNextPoint(4, 0));
            Assert.True(state.TrySetNextPoint(0, 4));
            Assert.Equal(3, state.PointCount);
            Assert.True(state.CanCompletePolygon);
            Assert.False(state.IsComplete);
        }

        [Fact]
        public void Polygon_Draft_Should_Accept_N_Points_And_Complete_Explicitly()
        {
            ViewportMeasurementViewModel draft = ViewportMeasurementViewModel.CreateNewPolygonDraft(new Point2D { X = 0, Y = 0 });
            draft.AddPolygonPoint(new Point2D { X = 4, Y = 0 });
            draft.AddPolygonPoint(new Point2D { X = 4, Y = 4 });
            draft.AddPolygonPoint(new Point2D { X = 0, Y = 4 });
            Assert.False(draft.IsComplete);
            Assert.True(draft.CompletePolygon());
            Assert.True(draft.IsComplete);
            Assert.Equal(4, draft.PolygonData!.Points.Count);
        }

        [Fact]
        public void Polygon_Draft_Should_Not_Complete_With_Fewer_Than_Three_Points()
        {
            ViewportMeasurementViewModel draft = ViewportMeasurementViewModel.CreateNewPolygonDraft(new Point2D { X = 0, Y = 0 });
            draft.AddPolygonPoint(new Point2D { X = 4, Y = 0 });
            Assert.False(draft.CompletePolygon());
            Assert.False(draft.IsComplete);
        }

        [Fact]
        public void Invalid_Self_Intersecting_Polygon_Should_Remain_A_Draft()
        {
            ViewportMeasurementViewModel draft = ViewportMeasurementViewModel.CreateNewPolygonDraft(new Point2D { X = 0, Y = 0 });
            draft.AddPolygonPoint(new Point2D { X = 4, Y = 4 });
            draft.AddPolygonPoint(new Point2D { X = 0, Y = 4 });
            draft.AddPolygonPoint(new Point2D { X = 4, Y = 0 });
            Assert.False(draft.CompletePolygon());
            Assert.False(draft.IsComplete);
        }
    }
}
