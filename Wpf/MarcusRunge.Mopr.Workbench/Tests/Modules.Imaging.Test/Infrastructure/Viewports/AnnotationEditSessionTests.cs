using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class AnnotationEditSessionTests
    {
        [Fact]
        public void CancelAnnotationEdit_Should_Restore_Position_And_Text()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = 10, Y = 20 }, "Original");

            measurement.BeginAnnotationEdit();
            measurement.MoveAnnotation(new Point2D { X = 30, Y = 40 });
            measurement.UpdateAnnotationText("Changed");
            measurement.CancelAnnotationEdit();

            Assert.Equal(10, measurement.AnnotationImageX);
            Assert.Equal(20, measurement.AnnotationImageY);
            Assert.Equal("Original", measurement.AnnotationText);
            Assert.False(measurement.IsAnnotationEditing);
        }

        [Fact]
        public void CompleteAnnotationEdit_Should_Report_Only_Actual_Changes()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = 10, Y = 20 }, "Original");

            measurement.BeginAnnotationEdit();
            Assert.False(measurement.CompleteAnnotationEdit());
            measurement.BeginAnnotationEdit();
            measurement.MoveAnnotation(new Point2D { X = 11, Y = 20 });

            Assert.True(measurement.CompleteAnnotationEdit());
            Assert.False(measurement.IsAnnotationEditing);
        }

        [Fact]
        public void UpdateAnnotationText_Should_Validate_And_Normalize_Content()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = 10, Y = 20 }, "Original");

            measurement.UpdateAnnotationText(" First\r\nSecond ");

            Assert.Equal("First\nSecond", measurement.AnnotationText);
        }
    }
}
