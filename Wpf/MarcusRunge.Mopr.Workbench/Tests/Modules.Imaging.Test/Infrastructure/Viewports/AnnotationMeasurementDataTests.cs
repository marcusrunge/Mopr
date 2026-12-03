using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using System;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class AnnotationMeasurementDataTests
    {
        [Fact]
        public void CreateValidatedCopy_Should_Preserve_Multiline_Text_And_Copy_Location()
        {
            var source = new AnnotationMeasurementData { Location = new Point2D { X = 12.5, Y = 42.25 }, Text = "  First line\r\nSecond line  " };

            AnnotationMeasurementData copy = source.CreateValidatedCopy();

            Assert.Equal("First line\nSecond line", copy.Text);
            Assert.Equal(12.5, copy.Location.X);
            Assert.Equal(42.25, copy.Location.Y);
            Assert.NotSame(source.Location, copy.Location);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void CreateValidatedCopy_Should_Reject_Empty_Text(string? text)
        {
            var source = new AnnotationMeasurementData { Location = new Point2D { X = 1, Y = 2 }, Text = text };

            Assert.Throws<InvalidOperationException>(source.CreateValidatedCopy);
        }

        [Fact]
        public void CreateValidatedCopy_Should_Accept_Maximum_Text_Length()
        {
            var source = new AnnotationMeasurementData { Location = new Point2D { X = 1, Y = 2 }, Text = new string('A', AnnotationMeasurementData.MaximumTextLength) };

            AnnotationMeasurementData copy = source.CreateValidatedCopy();

            Assert.Equal(AnnotationMeasurementData.MaximumTextLength, copy.Text!.Length);
        }

        [Fact]
        public void CreateValidatedCopy_Should_Reject_Text_Above_Maximum_Length()
        {
            var source = new AnnotationMeasurementData { Location = new Point2D { X = 1, Y = 2 }, Text = new string('A', AnnotationMeasurementData.MaximumTextLength + 1) };

            Assert.Throws<InvalidOperationException>(source.CreateValidatedCopy);
        }

        [Theory]
        [InlineData(double.NaN, 1)]
        [InlineData(1, double.PositiveInfinity)]
        public void CreateValidatedCopy_Should_Reject_NonFinite_Location(double x, double y)
        {
            var source = new AnnotationMeasurementData { Location = new Point2D { X = x, Y = y }, Text = "Valid" };

            Assert.Throws<InvalidOperationException>(source.CreateValidatedCopy);
        }
    }
}
