using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class AnnotationMeasurementViewModelTests
    {
        [Fact]
        public void CreateNewAnnotation_Should_Create_Complete_Change_Data()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = 30, Y = 40 }, "Review\nrequired");

            Assert.Equal(MeasurementType.Annotation, measurement.MeasurementType);
            Assert.True(measurement.IsComplete);
            Assert.Equal(30, measurement.AnnotationImageX);
            Assert.Equal(40, measurement.AnnotationImageY);
            Assert.Equal("Review\nrequired", measurement.AnnotationText);
            var data = Assert.IsType<AnnotationMeasurementData>(measurement.ToChangeData().Data);
            Assert.Equal("Review\nrequired", data.Text);
            Assert.Equal(30, data.Location.X);
            Assert.Equal(40, data.Location.Y);
        }

        [Fact]
        public void CreateLoadedAnnotation_Should_Preserve_Identity_Metadata_And_Content()
        {
            Guid entityId = Guid.NewGuid();
            DateTime createdAtUtc = new(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
            DateTime modifiedAtUtc = createdAtUtc.AddMinutes(5);
            var data = new AnnotationMeasurementData { Location = new Point2D { X = 10, Y = 20 }, Text = "Tumor margin" };

            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoadedAnnotation(entityId, data, "Title", "Description", createdAtUtc, modifiedAtUtc);

            Assert.Equal(entityId, measurement.Id);
            Assert.Equal("Title", measurement.Title);
            Assert.Equal("Description", measurement.Description);
            Assert.Equal(createdAtUtc, measurement.CreatedAtUtc);
            Assert.Equal(modifiedAtUtc, measurement.ModifiedAtUtc);
            Assert.Equal("Tumor margin", measurement.AnnotationText);
        }

        [Fact]
        public void CreateLoaded_Should_Accept_Annotation_Contract()
        {
            var data = new AnnotationMeasurementData { Location = new Point2D { X = 10, Y = 20 }, Text = "Control point" };

            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoaded(Guid.NewGuid(), MeasurementType.Annotation, data, null, null, DateTime.UtcNow, null);

            Assert.Equal(MeasurementType.Annotation, measurement.MeasurementType);
            Assert.Equal("Control point", measurement.AnnotationText);
        }
    }
}
