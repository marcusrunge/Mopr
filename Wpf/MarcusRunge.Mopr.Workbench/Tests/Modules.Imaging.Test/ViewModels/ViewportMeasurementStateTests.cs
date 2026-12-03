using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class ViewportMeasurementStateTests
    {
        [Fact]
        public void SetMeasurementType_Should_Accept_Annotation_And_Clear_Previous_Draft_State()
        {
            var state = new ViewportMeasurementState();
            Assert.True(state.TrySetNextPoint(1, 2));

            state.SetMeasurementType(MeasurementType.Annotation);

            Assert.Equal(MeasurementType.Annotation, state.MeasurementType);
            Assert.False(state.HasPoint1);
            Assert.False(state.HasPreviewPoint);
        }

        [Fact]
        public void Length_State_Should_Complete_After_Two_Points()
        {
            var state = new ViewportMeasurementState();

            Assert.Equal(2, state.RequiredPointCount);
            Assert.True(state.TrySetNextPoint(1, 2));
            Assert.Equal(1, state.PointCount);
            Assert.True(state.TrySetNextPoint(3, 4));

            Assert.True(state.IsComplete);
            Assert.Equal(2, state.PointCount);
        }

        [Fact]
        public void Angle_State_Should_Map_Three_Points_And_Reject_Degenerate_Arm()
        {
            var state = new ViewportMeasurementState(MeasurementType.Angle);

            Assert.Equal(3, state.RequiredPointCount);
            Assert.True(state.TrySetNextPoint(1, 2));
            Assert.Equal(1, state.PointCount);
            Assert.True(state.TrySetNextPoint(3, 4));
            Assert.Equal(3, state.VertexX);
            Assert.Equal(4, state.VertexY);
            Assert.False(state.IsComplete);
            Assert.False(state.TrySetNextPoint(3, 4));
            Assert.False(state.IsComplete);
            Assert.True(state.TrySetNextPoint(5, 6));
            Assert.Equal(5, state.Point2X);
            Assert.Equal(6, state.Point2Y);
            Assert.True(state.IsComplete);
        }

        [Fact]
        public void Rectangle_State_Should_Complete_After_Two_Confirmed_Points()
        {
            var state = new ViewportMeasurementState(MeasurementType.Rectangle);

            Assert.Equal(2, state.RequiredPointCount);
            Assert.True(state.TrySetNextPoint(1, 2));
            Assert.False(state.IsComplete);
            Assert.True(state.TrySetNextPoint(3, 4));
            Assert.True(state.IsComplete);
            Assert.Equal(3, state.Point2X);
            Assert.Equal(4, state.Point2Y);
        }

        [Fact]
        public void Type_Change_Should_Clear_Points_And_Preview()
        {
            var state = new ViewportMeasurementState(MeasurementType.Angle);
            state.TrySetNextPoint(1, 2);
            state.SetPreviewPoint(3, 4);
            state.SetMeasurementType(MeasurementType.Length);

            Assert.Equal(MeasurementType.Length, state.MeasurementType);
            Assert.Equal(2, state.RequiredPointCount);
            Assert.Equal(0, state.PointCount);
            Assert.False(state.HasPreviewPoint);
        }
    }
}
