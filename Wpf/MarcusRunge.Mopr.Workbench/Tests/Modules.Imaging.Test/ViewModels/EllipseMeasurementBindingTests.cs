using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class EllipseMeasurementBindingTests
    {
        [Fact]
        public void CreateLoadedEllipse_Should_Preserve_Identity_Metadata_And_Canonical_Geometry()
        {
            Guid entityId = Guid.NewGuid();
            DateTime createdAtUtc = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
            DateTime modifiedAtUtc = createdAtUtc.AddMinutes(5);
            EllipseMeasurementData data = CreateData(225);

            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoadedEllipse(entityId, data, "Ellipse", "Loaded ROI", createdAtUtc, modifiedAtUtc);

            Assert.Equal(entityId, measurement.Id);
            Assert.Equal(MeasurementType.Ellipse, measurement.MeasurementType);
            Assert.True(measurement.IsComplete);
            Assert.False(measurement.IsDraft);
            Assert.Equal("Ellipse", measurement.Title);
            Assert.Equal("Loaded ROI", measurement.Description);
            Assert.Equal(createdAtUtc, measurement.CreatedAtUtc);
            Assert.Equal(modifiedAtUtc, measurement.ModifiedAtUtc);
            AssertEllipse(measurement.EllipseData, 10, 20, 12, 8, 45);
        }

        [Fact]
        public void EllipseData_Should_Return_A_Defensive_Copy()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoadedEllipse(Guid.NewGuid(), CreateData(), null, null, DateTime.UtcNow, null);

            EllipseMeasurementData first = Assert.IsType<EllipseMeasurementData>(measurement.EllipseData);
            first.Center.X = 100;
            first.Width = 200;
            EllipseMeasurementData second = Assert.IsType<EllipseMeasurementData>(measurement.EllipseData);

            Assert.NotSame(first, second);
            Assert.NotSame(first.Center, second.Center);
            AssertEllipse(second, 10, 20, 12, 8, 30);
        }

        [Fact]
        public void CreateLoaded_Should_Accept_Matching_Ellipse_Type_And_Reject_Mismatched_Data()
        {
            Guid entityId = Guid.NewGuid();
            DateTime createdAtUtc = DateTime.UtcNow;

            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoaded(entityId, MeasurementType.Ellipse, CreateData(), null, null, createdAtUtc, null);

            Assert.Equal(entityId, measurement.Id);
            Assert.Equal(MeasurementType.Ellipse, measurement.MeasurementType);
            Assert.Throws<NotSupportedException>(() => ViewportMeasurementViewModel.CreateLoaded(entityId, MeasurementType.Ellipse, new RectangleMeasurementData(), null, null, createdAtUtc, null));
        }

        [Fact]
        public void ToChangeData_Should_Return_Validated_Independent_Ellipse_Data()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoadedEllipse(Guid.NewGuid(), CreateData(225), "Ellipse", "ROI", DateTime.UtcNow, null);

            var changeData = measurement.ToChangeData();
            EllipseMeasurementData data = Assert.IsType<EllipseMeasurementData>(changeData.Data);

            Assert.Equal(MeasurementType.Ellipse, changeData.MeasurementType);
            Assert.Equal("Ellipse", changeData.Title);
            Assert.Equal("ROI", changeData.Description);
            AssertEllipse(data, 10, 20, 12, 8, 45);
            Assert.NotSame(measurement.EllipseData, data);
        }

        private static EllipseMeasurementData CreateData(double rotation = 30) => new()
        {
            Version = 2,
            Center = new Point2D { X = 10, Y = 20 },
            Width = 12,
            Height = 8,
            RotationDegrees = rotation
        };

        private static void AssertEllipse(EllipseMeasurementData? data, double centerX, double centerY, double width, double height, double rotation)
        {
            EllipseMeasurementData ellipse = Assert.IsType<EllipseMeasurementData>(data);
            Assert.Equal(centerX, ellipse.Center.X);
            Assert.Equal(centerY, ellipse.Center.Y);
            Assert.Equal(width, ellipse.Width);
            Assert.Equal(height, ellipse.Height);
            Assert.Equal(rotation, ellipse.RotationDegrees);
        }
    }
}
