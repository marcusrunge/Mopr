using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Moq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class RectangleEditSessionTests
    {
        [Fact]
        public void Geometry_Drag_Should_Commit_One_Change_And_Cancel_Should_Restore_Without_Change()
        {
            var changeService = new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict);
            changeService.Setup(service => service.MarkModified(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()));
            changeService.Setup(service => service.CreateLoadedMeasurement(It.IsAny<Guid>(), It.IsAny<MeasurementType>(), It.IsAny<MeasurementData>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>()))
                .Returns((Guid id, MeasurementType type, MeasurementData data, string? title, string? description, DateTime createdAt, DateTime? modifiedAt) => ViewportMeasurementViewModel.CreateLoaded(id, type, data, title, description, createdAt, modifiedAt));
            var store = new ImagingMeasurementSessionStore(changeService.Object);
            var key = new ImagingMeasurementInstanceKey("study", "series", "instance", 0);
            var measurement = ViewportMeasurementViewModel.CreateLoadedRectangle(Guid.NewGuid(), CreateData(10, 10, 8, 6), null, null, DateTime.UtcNow, null);
            store.Load(key, measurement);

            measurement.BeginRectangleEdit();
            measurement.UpdateRectangleEdit(CreateData(11, 12, 8, 6));
            measurement.UpdateRectangleEdit(CreateData(13, 14, 8, 6));
            Assert.Equal(13, measurement.RectangleData!.Center.X);
            Assert.Null(measurement.ModifiedAtUtc);
            changeService.Verify(service => service.MarkModified(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()), Times.Never);

            Assert.True(measurement.CompleteRectangleEdit());
            Assert.NotNull(measurement.ModifiedAtUtc);
            changeService.Verify(service => service.MarkModified(measurement, It.Is<ViewportMeasurementViewModel>(original => Assert.IsType<RectangleMeasurementData>(original.ToChangeData().Data).Center.X == 10 && Assert.IsType<RectangleMeasurementData>(original.ToChangeData().Data).Center.Y == 10), key.StudyInstanceUid, key.SeriesInstanceUid, key.SopInstanceUid, key.FrameIndex), Times.Once);

            measurement.BeginRectangleEdit();
            measurement.UpdateRectangleEdit(CreateData(25, 30, 12, 9, 45));
            measurement.CancelRectangleEdit();
            Assert.Equal(13, measurement.RectangleData!.Center.X);
            Assert.Equal(14, measurement.RectangleData.Center.Y);
            Assert.Equal(8, measurement.RectangleData.Width);
            Assert.Equal(6, measurement.RectangleData.Height);
            Assert.Equal(0, measurement.RectangleData.RotationDegrees);
            Assert.False(measurement.IsRectangleEditing);
            changeService.Verify(service => service.MarkModified(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()), Times.Once);
            changeService.Verify(service => service.CreateLoadedMeasurement(It.IsAny<Guid>(), It.IsAny<MeasurementType>(), It.IsAny<MeasurementData>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>()), Times.Once);
            changeService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Rectangle_Handle_Layout_Should_Expose_Eight_Resize_Handles_And_Separate_Rotation_Handle()
        {
            RectangleOverlayGeometry rectangle = RectangleOverlayGeometry.Create(CreateData(20, 30, 10, 8, 45));
            var viewport = new ViewportImageGeometry(1, 1, 0, 0, 100, 100);
            RectangleHandleLayout layout = RectangleHandleLayout.Create(rectangle, viewport);

            Assert.Equal(8, layout.ResizeHandles.Count);
            Assert.NotEqual(layout.NorthHandle, layout.RotationHandle);
            Assert.True(layout.TryHit(layout.ResizeHandles[RectangleResizeHandle.SouthEast], 7, out var mode, out var handle));
            Assert.Equal(RectangleInteractionMode.Resize, mode);
            Assert.Equal(RectangleResizeHandle.SouthEast, handle);
            Assert.True(layout.TryHit(layout.RotationHandle, 7, out mode, out _));
            Assert.Equal(RectangleInteractionMode.Rotate, mode);

            RectangleHandleLayout overlappingLayout = RectangleHandleLayout.Create(rectangle, viewport, 2);
            Assert.True(overlappingLayout.TryHit(overlappingLayout.NorthHandle, 7, out mode, out handle));
            Assert.Equal(RectangleInteractionMode.Resize, mode);
            Assert.Equal(RectangleResizeHandle.North, handle);
        }

        private static RectangleMeasurementData CreateData(double centerX, double centerY, double width, double height, double rotation = 0) => new()
        {
            Center = new Point2D { X = centerX, Y = centerY },
            Width = width,
            Height = height,
            RotationDegrees = rotation
        };
    }
}
