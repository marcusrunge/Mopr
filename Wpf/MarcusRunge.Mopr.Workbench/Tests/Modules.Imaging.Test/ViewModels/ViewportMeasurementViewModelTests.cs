using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System.Collections.Generic;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class ViewportMeasurementViewModelTests
    {
        [Theory]
        [InlineData(30.0, 1.7320508075688772, 1.0, 1.0, 0.0)]
        [InlineData(45.0, 1.0, 1.0, 1.0, 0.0)]
        [InlineData(90.0, 1.0, 0.0, 0.0, 1.0)]
        [InlineData(180.0, -1.0, 0.0, 1.0, 0.0)]
        public void AngleDegrees_Should_Calculate_Expected_Angle(double expected, double point1X, double point1Y, double point2X, double point2Y)
        {
            ViewportMeasurementViewModel measurement = CreateAngle(point1X, point1Y, point2X, point2Y);

            Assert.Equal(MeasurementType.Angle, measurement.MeasurementType);
            Assert.InRange(Math.Abs(expected - measurement.AngleDegrees!.Value), 0.0, 1e-8);
            Assert.InRange(measurement.AngleDegrees.Value, 0.0, 180.0);
        }

        [Theory]
        [InlineData(30.0, 330.0)]
        [InlineData(45.0, 315.0)]
        [InlineData(90.0, 270.0)]
        [InlineData(135.0, 225.0)]
        [InlineData(180.0, 180.0)]
        public void Reflex_Angle_Should_Be_Complement_Of_Inner_Angle(double expectedInner, double expectedReflex)
        {
            var radians = expectedInner * Math.PI / 180.0;
            var measurement = CreateAngle(1, 0, Math.Cos(radians), Math.Sin(radians));
            Assert.Equal(AngleMeasurementMode.Inner, measurement.AngleMode);
            Assert.Equal(expectedInner, measurement.InnerAngleDegrees!.Value, 8);
            Assert.Equal(expectedReflex, measurement.ReflexAngleDegrees!.Value, 8);

            measurement.AngleMode = AngleMeasurementMode.Reflex;

            Assert.Equal(expectedReflex, measurement.AngleDegrees!.Value, 8);
            Assert.Equal(AngleMeasurementMode.Reflex, Assert.IsType<AngleMeasurementData>(measurement.ToChangeData().Data).AngleMode);
        }

        [Fact]
        public void Incomplete_Angle_And_Reflex_Preview_Should_Avoid_Invalid_Values()
        {
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = 1, Y = 0 });
            measurement.AngleMode = AngleMeasurementMode.Reflex;
            Assert.Null(measurement.AngleDegrees);
            Assert.Null(measurement.ReflexAngleDegrees);

            measurement.SetVertex(new Point2D { X = 0, Y = 0 });
            measurement.SetPreviewPoint(Math.Cos(Math.PI / 6), Math.Sin(Math.PI / 6));

            Assert.Equal(330.0, measurement.PreviewAngleDegrees!.Value, 8);
            Assert.True(double.IsFinite(measurement.PreviewAngleDegrees.Value));
        }

        [Fact]
        public void Angle_Mode_Change_Should_Notify_Dependent_Properties_And_Persist_Through_Loading()
        {
            var measurement = CreateAngle(1, 0, 0, 1);
            var changedProperties = new List<string?>();
            measurement.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName);

            measurement.AngleMode = AngleMeasurementMode.Reflex;
            var payload = Assert.IsType<AngleMeasurementData>(measurement.ToChangeData().Data);
            var loaded = ViewportMeasurementViewModel.CreateLoaded(measurement.Id, MeasurementType.Angle, payload, null, null, measurement.CreatedAtUtc, measurement.ModifiedAtUtc);

            Assert.Contains(nameof(ViewportMeasurementViewModel.AngleMode), changedProperties);
            Assert.Contains(nameof(ViewportMeasurementViewModel.IsInnerAngle), changedProperties);
            Assert.Contains(nameof(ViewportMeasurementViewModel.IsReflexAngle), changedProperties);
            Assert.Contains(nameof(ViewportMeasurementViewModel.InnerAngleDegrees), changedProperties);
            Assert.Contains(nameof(ViewportMeasurementViewModel.ReflexAngleDegrees), changedProperties);
            Assert.Contains(nameof(ViewportMeasurementViewModel.AngleDegrees), changedProperties);
            Assert.Contains(nameof(ViewportMeasurementViewModel.LabelText), changedProperties);
            Assert.Contains(nameof(ViewportMeasurementViewModel.PreviewAngleDegrees), changedProperties);
            int notificationCount = changedProperties.Count;
            measurement.AngleMode = AngleMeasurementMode.Reflex;
            Assert.Equal(notificationCount, changedProperties.Count);
            Assert.Equal(1, changedProperties.Count(propertyName => propertyName == nameof(ViewportMeasurementViewModel.AngleMode)));
            Assert.Equal(AngleMeasurementMode.Reflex, loaded.AngleMode);
            Assert.Equal(measurement.Id, loaded.Id);
            Assert.Equal(270.0, loaded.AngleDegrees!.Value, 8);
        }

        [Fact]
        public void AngleDegrees_Should_Use_Anisotropic_Pixel_Spacing()
        {
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = 1, Y = 1 });
            measurement.SetPixelSpacing(2, 1);
            measurement.SetVertex(new Point2D { X = 0, Y = 0 });
            measurement.Complete(1, 0);

            Assert.Equal(26.5650511771, measurement.AngleDegrees!.Value, 8);
            Assert.IsType<AngleMeasurementData>(measurement.ToChangeData().Data);
        }

        [Theory]
        [InlineData(1.0, 2.0)]
        [InlineData(2.0, 2.0)]
        public void Complete_Should_Reject_Angle_Arms_That_Collapse_At_Vertex(double point1X, double point2X)
        {
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = point1X, Y = 2 });
            measurement.SetVertex(new Point2D { X = 2, Y = 2 });

            Assert.Throws<InvalidOperationException>(() => measurement.Complete(point2X, 2));
            Assert.False(measurement.IsComplete);
            Assert.Null(measurement.AngleDegrees);
        }

        [Fact]
        public void Change_Data_Should_Reject_Inconsistent_Type_And_NonFinite_Angle_Points()
        {
            Assert.Throws<ArgumentException>(() => new ImagingMeasurementChangeData(MeasurementType.Angle, new LengthMeasurementData()));
            var invalidAngle = new AngleMeasurementData { Point1 = new Point2D { X = double.PositiveInfinity, Y = 1 }, Vertex = new Point2D { X = 0, Y = 0 }, Point2 = new Point2D { X = 1, Y = 0 } };
            Assert.Throws<ArgumentException>(() => new ImagingMeasurementChangeData(MeasurementType.Angle, invalidAngle));
        }

        [Fact]
        public void AngleDegrees_Should_Remain_Finite_For_Nearly_Collinear_Arms()
        {
            var measurement = CreateAngle(1, 1e-12, 1, 0);

            Assert.True(double.IsFinite(measurement.AngleDegrees!.Value));
            Assert.InRange(measurement.AngleDegrees.Value, 0, 0.000001);
        }

        [Fact]
        public void NonFinite_Points_Should_Be_Rejected_Before_They_Reach_The_Draft_Or_Payload()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = double.NaN, Y = 1 }));
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = 1, Y = 0 });
            Assert.Throws<ArgumentOutOfRangeException>(() => measurement.SetPreviewPoint(double.PositiveInfinity, 0));
        }

        private static ViewportMeasurementViewModel CreateAngle(double point1X, double point1Y, double point2X, double point2Y)
        {
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = point1X, Y = point1Y });
            measurement.SetVertex(new Point2D { X = 0, Y = 0 });
            measurement.Complete(point2X, point2Y);
            return measurement;
        }
    }
}
