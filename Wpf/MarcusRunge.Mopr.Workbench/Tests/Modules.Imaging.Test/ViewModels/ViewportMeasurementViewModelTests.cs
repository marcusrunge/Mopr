using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class ViewportMeasurementViewModelTests
    {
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

        [Fact]
        public void AngleDegrees_Should_Remain_Finite_For_Nearly_Collinear_Arms()
        {
            var measurement = CreateAngle(1, 1e-12, 1, 0);

            Assert.True(double.IsFinite(measurement.AngleDegrees!.Value));
            Assert.InRange(measurement.AngleDegrees.Value, 0, 0.000001);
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

        [Fact]
        public void Change_Data_Should_Reject_Inconsistent_Type_And_NonFinite_Angle_Points()
        {
            Assert.Throws<ArgumentException>(() => new ImagingMeasurementChangeData(MeasurementType.Angle, new LengthMeasurementData()));
            var invalidAngle = new AngleMeasurementData { Point1 = new Point2D { X = double.PositiveInfinity, Y = 1 }, Vertex = new Point2D { X = 0, Y = 0 }, Point2 = new Point2D { X = 1, Y = 0 } };
            Assert.Throws<ArgumentException>(() => new ImagingMeasurementChangeData(MeasurementType.Angle, invalidAngle));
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
        public void Loaded_Rectangle_Should_Preserve_Identity_Metadata_And_Geometry()
        {
            Guid entityId = Guid.NewGuid();
            DateTime createdAtUtc = DateTime.UtcNow.AddHours(-2);
            DateTime modifiedAtUtc = DateTime.UtcNow.AddMinutes(-3);
            var data = CreateRectangleData();
            data.RotationDegrees = 225;

            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoaded(entityId, MeasurementType.Rectangle, data, "Title", "Description", createdAtUtc, modifiedAtUtc);
            RectangleMeasurementData loaded = measurement.RectangleData ?? throw new InvalidOperationException("Rectangle geometry was not loaded.");

            Assert.Equal(entityId, measurement.Id);
            Assert.Equal(MeasurementType.Rectangle, measurement.MeasurementType);
            Assert.Equal("Title", measurement.Title);
            Assert.Equal("Description", measurement.Description);
            Assert.Equal(createdAtUtc, measurement.CreatedAtUtc);
            Assert.Equal(modifiedAtUtc, measurement.ModifiedAtUtc);
            Assert.Equal(data.Center.X, loaded.Center.X);
            Assert.Equal(data.Center.Y, loaded.Center.Y);
            Assert.Equal(data.Width, loaded.Width);
            Assert.Equal(data.Height, loaded.Height);
            Assert.Equal(45, loaded.RotationDegrees);
            Assert.False(measurement.IsDraft);
        }

        [Fact]
        public void NonFinite_Points_Should_Be_Rejected_Before_They_Reach_The_Draft_Or_Payload()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = double.NaN, Y = 1 }));
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = 1, Y = 0 });
            Assert.Throws<ArgumentOutOfRangeException>(() => measurement.SetPreviewPoint(double.PositiveInfinity, 0));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(180)]
        [InlineData(360)]
        [InlineData(-180)]
        [InlineData(-90)]
        [InlineData(270)]
        public void Rectangle_Change_Data_Should_Normalize_Rotation(double rotationDegrees)
        {
            var source = new RectangleMeasurementData { Center = new Point2D { X = 3, Y = 4 }, Width = 5, Height = 6, RotationDegrees = rotationDegrees };

            var changeData = new ImagingMeasurementChangeData(MeasurementType.Rectangle, source);
            var normalized = Assert.IsType<RectangleMeasurementData>(changeData.Data);

            Assert.InRange(normalized.RotationDegrees, 0, Math.BitDecrement(180.0));
            Assert.Equal(((rotationDegrees % 180) + 180) % 180, normalized.RotationDegrees);
            Assert.Equal(rotationDegrees, source.RotationDegrees);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(1, 0)]
        [InlineData(-1, 1)]
        [InlineData(1, -1)]
        [InlineData(double.NaN, 1)]
        [InlineData(double.PositiveInfinity, 1)]
        [InlineData(double.NegativeInfinity, 1)]
        [InlineData(1, double.NaN)]
        [InlineData(1, double.PositiveInfinity)]
        [InlineData(1, double.NegativeInfinity)]
        public void Rectangle_Change_Data_Should_Reject_Invalid_Dimensions(double width, double height)
        {
            var invalid = new RectangleMeasurementData { Center = new Point2D { X = 0, Y = 0 }, Width = width, Height = height };

            Assert.Throws<ArgumentException>(() => new ImagingMeasurementChangeData(MeasurementType.Rectangle, invalid));
        }

        [Theory]
        [InlineData(double.NaN, 1)]
        [InlineData(double.PositiveInfinity, 1)]
        [InlineData(double.NegativeInfinity, 1)]
        [InlineData(1, double.NaN)]
        [InlineData(1, double.PositiveInfinity)]
        [InlineData(1, double.NegativeInfinity)]
        public void Rectangle_Change_Data_Should_Reject_NonFinite_Center(double x, double y)
        {
            var invalid = CreateRectangleData();
            invalid.Center = new Point2D { X = x, Y = y };

            Assert.Throws<ArgumentException>(() => new ImagingMeasurementChangeData(MeasurementType.Rectangle, invalid));
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void Rectangle_Change_Data_Should_Reject_NonFinite_Rotation(double rotationDegrees)
        {
            var invalid = CreateRectangleData();
            invalid.RotationDegrees = rotationDegrees;

            Assert.Throws<ArgumentOutOfRangeException>(() => new ImagingMeasurementChangeData(MeasurementType.Rectangle, invalid));
        }

        [Fact]
        public void Rectangle_Change_Data_Should_Reject_Type_Data_Mismatch()
        {
            Assert.Throws<ArgumentException>(() => new ImagingMeasurementChangeData(MeasurementType.Rectangle, new LengthMeasurementData()));
            Assert.Throws<ArgumentException>(() => new ImagingMeasurementChangeData(MeasurementType.Length, CreateRectangleData()));
        }

        [Fact]
        public void Rectangle_Edit_Label_Should_Return_To_Statistics_After_Cancel()
        {
            ViewportMeasurementViewModel measurement = CreateLoadedRectangleForEditing();
            string selectedLabel = measurement.RectangleOverlayLabelText;
            measurement.BeginRectangleEdit(RectangleInteractionMode.Move);
            measurement.UpdateRectangleEdit(new RectangleMeasurementData { Center = new Point2D { X = 30, Y = 40 }, Width = 8, Height = 6, RotationDegrees = 15 });

            measurement.CancelRectangleEdit();

            Assert.Equal(selectedLabel, measurement.RectangleOverlayLabelText);
            Assert.Equal(RectangleInteractionMode.None, measurement.RectangleEditMode);
            Assert.False(measurement.IsRectangleEditing);
        }

        [Fact]
        public void Rectangle_From_Reversed_Points_Should_Keep_Positive_Geometry()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewRectangle(new Point2D { X = 8, Y = 10 }, new Point2D { X = 2, Y = 4 });
            RectangleMeasurementData rectangle = Assert.IsType<RectangleMeasurementData>(measurement.ToChangeData().Data);

            Assert.Equal(5, rectangle.Center.X);
            Assert.Equal(7, rectangle.Center.Y);
            Assert.Equal(6, rectangle.Width);
            Assert.Equal(6, rectangle.Height);
        }

        [Fact]
        public void Rectangle_From_Two_Points_Should_Create_Complete_Axis_Aligned_Geometry()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewRectangle(new Point2D { X = 2, Y = 4 }, new Point2D { X = 8, Y = 10 });
            RectangleMeasurementData rectangle = Assert.IsType<RectangleMeasurementData>(measurement.ToChangeData().Data);

            Assert.Equal(MeasurementType.Rectangle, measurement.MeasurementType);
            Assert.True(measurement.IsComplete);
            Assert.Equal(5, rectangle.Center.X);
            Assert.Equal(7, rectangle.Center.Y);
            Assert.Equal(6, rectangle.Width);
            Assert.Equal(6, rectangle.Height);
            Assert.Equal(0, rectangle.RotationDegrees);
        }

        [Theory]
        [InlineData(double.NaN, 1)]
        [InlineData(double.PositiveInfinity, 1)]
        [InlineData(double.NegativeInfinity, 1)]
        public void Rectangle_From_Two_Points_Should_Reject_NonFinite_Coordinates(double x, double y)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ViewportMeasurementViewModel.CreateNewRectangle(new Point2D { X = x, Y = 0 }, new Point2D { X = 1, Y = y }));
        }

        [Theory]
        [InlineData(0, 4)]
        [InlineData(4, 0)]
        public void Rectangle_From_Two_Points_Should_Reject_Zero_Dimension(double point2X, double point2Y)
        {
            Assert.Throws<ArgumentException>(() => ViewportMeasurementViewModel.CreateNewRectangle(new Point2D { X = 0, Y = 0 }, new Point2D { X = point2X, Y = point2Y }));
        }

        [Fact]
        public void Rectangle_Overlay_Label_And_Image_Position_Should_Use_Frame_Statistics_And_Image_Coordinates()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateNewRectangle(new Point2D { X = 10, Y = 20 }, new Point2D { X = 20, Y = 30 });
            var ctFrame = new DicomImageFrame("ct.dcm", "1.2.3", 7, 1, 40, 40, [.. Enumerable.Repeat(-414.6, 1600)], null, null, "MONOCHROME2", "CT") { PixelSpacingX = 0.5, PixelSpacingY = 0.75 };
            measurement.SetDicomFrameContext(ctFrame);
            measurement.RefreshRectangleStatistics(ctFrame);
            measurement.IsSelected = true;

            Assert.Equal(15, measurement.RectangleCenterImageX);
            Assert.Equal(25, measurement.RectangleCenterImageY);
            Assert.Equal(7, measurement.FrameIndex);
            Assert.EndsWith("px", measurement.RectangleImagePositionXText, StringComparison.Ordinal);
            Assert.EndsWith("px", measurement.RectangleImagePositionYText, StringComparison.Ordinal);
            Assert.Contains(string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0.#} × {1:0.#} mm", 5, 7.5), measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
            Assert.Contains(string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0.#}°", measurement.RectangleOrientationDegrees), measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
            Assert.Contains($"Ø {measurement.RectangleAverageText} · n=100", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);

            measurement.IsSelected = false;
            Assert.Contains(measurement.RectangleAverageText, measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
            Assert.Contains("HU", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
            Assert.DoesNotContain("n=", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);

            measurement.RefreshRectangleStatistics(new DicomImageFrame("mr.dcm", "1.2.4", 7, 1, 40, 40, [.. Enumerable.Repeat(-2.5, 1600)], null, null, "MONOCHROME2", "MR") { PixelSpacingX = 0.5, PixelSpacingY = 0.75 });
            Assert.Contains(measurement.RectangleAverageText, measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
            Assert.DoesNotContain("HU", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
            measurement.IsSelected = true;
            Assert.Contains($"Ø {measurement.RectangleAverageText}", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
            Assert.Contains("n=100", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
            Assert.DoesNotContain("HU", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);

            Assert.DoesNotContain("X ", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
            Assert.DoesNotContain("Y ", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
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
        public void Selected_Rectangle_Move_Label_Should_Show_Live_Image_Position()
        {
            ViewportMeasurementViewModel measurement = CreateLoadedRectangleForEditing();
            measurement.BeginRectangleEdit(RectangleInteractionMode.Move);
            measurement.UpdateRectangleEdit(new RectangleMeasurementData { Center = new Point2D { X = 25.5, Y = 31.5 }, Width = 8, Height = 6, RotationDegrees = 15 });

            Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture, "X {0:0.#} · Y {1:0.#} px", 25.5, 31.5), measurement.RectangleOverlayLabelText);

            measurement.CompleteRectangleEdit();
            Assert.DoesNotContain("X ", measurement.RectangleOverlayLabelText, StringComparison.Ordinal);
        }

        [Fact]
        public void Selected_Rectangle_Resize_Label_Should_Show_Live_Dimensions()
        {
            ViewportMeasurementViewModel measurement = CreateLoadedRectangleForEditing();
            measurement.SetPixelSpacing(0.5, 0.75);
            measurement.BeginRectangleEdit(RectangleInteractionMode.Resize);
            measurement.UpdateRectangleEdit(new RectangleMeasurementData { Center = new Point2D { X = 12, Y = 22 }, Width = 12, Height = 10, RotationDegrees = 15 });

            Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0.#} × {1:0.#} mm", 6.0, 7.5), measurement.RectangleOverlayLabelText);
        }

        [Fact]
        public void Selected_Rectangle_Rotate_Label_Should_Show_Live_Orientation()
        {
            ViewportMeasurementViewModel measurement = CreateLoadedRectangleForEditing();
            measurement.BeginRectangleEdit(RectangleInteractionMode.Rotate);
            measurement.UpdateRectangleEdit(new RectangleMeasurementData
            {
                Center = new Point2D { X = 10, Y = 20 },
                Width = 8,
                Height = 6,
                RotationDegrees = 42
            });

            string expectedLabel = string.Format(System.Globalization.CultureInfo.CurrentCulture, Properties.Resources.ResourceManager.GetString("Measurement_RectangleOverlayEditingRotateFormat", System.Globalization.CultureInfo.CurrentUICulture) ?? throw new InvalidOperationException("The rectangle rotation overlay resource is missing."), 42.0);

            Assert.Equal(expectedLabel, measurement.RectangleOverlayLabelText);
            Assert.Equal(RectangleInteractionMode.Rotate, measurement.RectangleEditMode);
            Assert.True(measurement.IsRectangleEditing);
        }

        private static ViewportMeasurementViewModel CreateAngle(double point1X, double point1Y, double point2X, double point2Y)
        {
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = point1X, Y = point1Y });
            measurement.SetVertex(new Point2D { X = 0, Y = 0 });
            measurement.Complete(point2X, point2Y);
            return measurement;
        }

        private static ViewportMeasurementViewModel CreateLoadedRectangleForEditing()
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoadedRectangle(
                Guid.NewGuid(),
                new RectangleMeasurementData { Center = new Point2D { X = 10, Y = 20 }, Width = 8, Height = 6, RotationDegrees = 15 },
                null,
                null,
                DateTime.UtcNow,
                null);
            measurement.IsSelected = true;
            return measurement;
        }

        private static RectangleMeasurementData CreateRectangleData() => new() { Center = new Point2D { X = 3, Y = 4 }, Width = 5, Height = 6, RotationDegrees = 0 };
    }
}