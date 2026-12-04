using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class AnnotationMeasurementDisplayTests
    {
        [Fact]
        public void DisplayTitle_Should_Use_First_Annotation_Text_Line()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = 10, Y = 20 }, "First line\nSecond line");

            Assert.Equal("First line", measurement.DisplayTitle);
        }

        [Fact]
        public void DisplayTitle_Should_Truncate_Long_Annotation_Text()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = 10, Y = 20 }, new string('A', 100));

            Assert.Equal(80, measurement.DisplayTitle.Length);
            Assert.EndsWith("...", measurement.DisplayTitle);
        }

        [Fact]
        public void UpdateAnnotationText_Should_Notify_DisplayTitle()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = 10, Y = 20 }, "Original");
            var changedProperties = new List<string?>();
            measurement.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName);

            measurement.UpdateAnnotationText("Changed");

            Assert.Equal("Changed", measurement.DisplayTitle);
            Assert.Contains(nameof(ViewportMeasurementViewModel.DisplayTitle), changedProperties);
        }
    }
}
