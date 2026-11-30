using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class EllipseEditSessionTests
    {
        [Theory]
        [InlineData((int)EllipseInteractionMode.Move)]
        [InlineData((int)EllipseInteractionMode.Resize)]
        [InlineData((int)EllipseInteractionMode.Rotate)]
        public void BeginEllipseEdit_Should_Capture_Mode_And_Snapshot(int modeValue)
        {
            ViewportMeasurementViewModel measurement = CreateMeasurement();
            EllipseInteractionMode mode = (EllipseInteractionMode)modeValue;

            measurement.BeginEllipseEdit(mode);
            measurement.UpdateEllipseEdit(CreateData(30, 40, 14, 10, 35));
            measurement.CancelEllipseEdit();

            Assert.False(measurement.IsEllipseEditing);
            Assert.Equal(EllipseInteractionMode.None, measurement.EllipseEditMode);
            AssertEllipse(measurement.EllipseData, 20, 30, 12, 8, 25);
        }

        [Fact]
        public void CompleteEllipseEdit_Should_Return_False_When_Geometry_Did_Not_Change()
        {
            ViewportMeasurementViewModel measurement = CreateMeasurement();
            DateTime? modifiedAt = measurement.ModifiedAtUtc;

            measurement.BeginEllipseEdit(EllipseInteractionMode.Move);
            measurement.UpdateEllipseEdit(CreateData(20, 30, 12, 8, 25));
            bool changed = measurement.CompleteEllipseEdit();

            Assert.False(changed);
            Assert.Equal(modifiedAt, measurement.ModifiedAtUtc);
        }

        [Theory]
        [InlineData((int)EllipseInteractionMode.Move, 24, 27, 12, 8, 25)]
        [InlineData((int)EllipseInteractionMode.Resize, 20, 30, 16, 10, 25)]
        [InlineData((int)EllipseInteractionMode.Rotate, 20, 30, 12, 8, 70)]
        public void CompleteEllipseEdit_Should_Commit_Changed_Geometry(int modeValue, double centerX, double centerY, double width, double height, double rotation)
        {
            ViewportMeasurementViewModel measurement = CreateMeasurement();
            Assert.Null(measurement.ModifiedAtUtc);

            measurement.BeginEllipseEdit((EllipseInteractionMode)modeValue);
            measurement.UpdateEllipseEdit(CreateData(centerX, centerY, width, height, rotation));
            bool changed = measurement.CompleteEllipseEdit();

            Assert.True(changed);
            Assert.False(measurement.IsEllipseEditing);
            Assert.Equal(EllipseInteractionMode.None, measurement.EllipseEditMode);
            Assert.NotNull(measurement.ModifiedAtUtc);
            AssertEllipse(measurement.EllipseData, centerX, centerY, width, height, rotation);
        }

        [Fact]
        public void UpdateEllipseEdit_Should_Normalize_And_Defensively_Copy_Geometry()
        {
            ViewportMeasurementViewModel measurement = CreateMeasurement();
            EllipseMeasurementData update = CreateData(22, 32, 18, 6, 225);
            measurement.BeginEllipseEdit(EllipseInteractionMode.Resize);

            measurement.UpdateEllipseEdit(update);
            update.Center.X = 100;
            update.Width = 200;
            bool changed = measurement.CompleteEllipseEdit();

            Assert.True(changed);
            AssertEllipse(measurement.EllipseData, 22, 32, 18, 6, 45);
        }

        [Fact]
        public void EllipseEdit_Should_Reject_Invalid_State_Transitions()
        {
            ViewportMeasurementViewModel measurement = CreateMeasurement();

            Assert.Throws<InvalidOperationException>(() => measurement.UpdateEllipseEdit(CreateData()));
            Assert.Throws<ArgumentOutOfRangeException>(() => measurement.BeginEllipseEdit(EllipseInteractionMode.None));
            measurement.BeginEllipseEdit();
            Assert.Throws<InvalidOperationException>(() => measurement.BeginEllipseEdit());
        }

        [Fact]
        public void NonEllipse_And_Incomplete_Ellipse_Should_Not_Start_Edit()
        {
            ViewportMeasurementViewModel length = ViewportMeasurementViewModel.CreateNewLength(new Point2D { X = 1, Y = 2 });

            Assert.Throws<InvalidOperationException>(() => length.BeginEllipseEdit());
        }

        private static ViewportMeasurementViewModel CreateMeasurement() => ViewportMeasurementViewModel.CreateLoadedEllipse(Guid.NewGuid(), CreateData(), null, null, DateTime.UtcNow.AddMinutes(-1), null);

        private static EllipseMeasurementData CreateData(double centerX = 20, double centerY = 30, double width = 12, double height = 8, double rotation = 25) => new()
        {
            Center = new Point2D { X = centerX, Y = centerY },
            Width = width,
            Height = height,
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
