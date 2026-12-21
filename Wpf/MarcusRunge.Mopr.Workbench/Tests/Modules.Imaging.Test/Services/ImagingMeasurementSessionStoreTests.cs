using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Moq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Services
{
    public sealed class ImagingMeasurementSessionStoreTests
    {
        [Fact]
        public void GetMeasurements_Should_Return_Same_Collection_For_Same_Instance()
        {
            var context = new TestContext();

            var first = context.Store.GetMeasurements(TestContext.InstanceKey);
            var second = context.Store.GetMeasurements(TestContext.InstanceKey);

            Assert.Same(first, second);
        }

        [Fact]
        public void Create_Should_Add_Measurement_And_Register_Created_Change()
        {
            var context = new TestContext();
            var measurement = CreateMeasurement();

            context.Store.Create(TestContext.InstanceKey, measurement);

            Assert.Same(measurement, Assert.Single(context.Store.GetMeasurements(TestContext.InstanceKey)));
            context.ChangeService.Verify(service => service.MarkCreated(measurement, TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
        }

        [Fact]
        public void Create_Annotation_Should_Register_Stable_Identity_In_Central_Tracker()
        {
            var tracker = new Mock<IImagingSessionChangeTracker>(MockBehavior.Strict);
            ImagingSessionChangeIdentity? capturedIdentity = null;
            ImagingMeasurementChangeData? capturedData = null;
            tracker.Setup(value => value.MarkChanged(It.IsAny<ImagingSessionChangeIdentity>(), ImagingSessionChangeState.Created, It.IsAny<ImagingMeasurementChangeData?>(), It.IsAny<ImagingMeasurementChangeData?>()))
                .Callback((ImagingSessionChangeIdentity identity, ImagingSessionChangeState state, ImagingMeasurementChangeData? original, ImagingMeasurementChangeData? current) =>
                {
                    Assert.Null(original);
                    capturedIdentity = identity;
                    capturedData = current;
                });
            var imaging = new Mock<IImagingService>();
            imaging.SetupGet(value => value.ImagingSessionChangeTracker).Returns(tracker.Object);
            var core = new Mock<ICore>();
            core.SetupGet(value => value.ImagingService).Returns(imaging.Object);
            var store = new ImagingMeasurementSessionStore(new ImagingMeasurementChangeService(core.Object));
            Guid entityId = Guid.NewGuid();
            var annotationData = new AnnotationMeasurementData { Location = new Point2D { X = 12, Y = 24 }, Text = "Review this finding" };
            ViewportMeasurementViewModel annotation = ViewportMeasurementViewModel.CreateLoaded(entityId, MeasurementType.Annotation, annotationData, "Finding", null, DateTime.UtcNow, null);

            store.Create(TestContext.InstanceKey, annotation);

            Assert.Same(annotation, Assert.Single(store.GetMeasurements(TestContext.InstanceKey)));
            Assert.NotNull(capturedIdentity);
            Assert.Equal(entityId, capturedIdentity.EntityId);
            Assert.Equal("Measurement", capturedIdentity.EntityType);
            Assert.Equal(TestContext.InstanceKey.StudyInstanceUid, capturedIdentity.StudyInstanceUid);
            Assert.Equal(TestContext.InstanceKey.SeriesInstanceUid, capturedIdentity.SeriesInstanceUid);
            Assert.Equal(TestContext.InstanceKey.SopInstanceUid, capturedIdentity.SopInstanceUid);
            Assert.Equal(TestContext.InstanceKey.FrameIndex, capturedIdentity.FrameIndex);
            Assert.NotNull(capturedData);
            Assert.Equal(MeasurementType.Annotation, capturedData.MeasurementType);
            Assert.Equal("Review this finding", Assert.IsType<AnnotationMeasurementData>(capturedData.Data).Text);
            tracker.VerifyAll();
        }

        [Fact]
        public void Load_Should_Not_Register_Change()
        {
            var context = new TestContext();
            var measurement = CreateMeasurement();

            context.Store.Load(TestContext.InstanceKey, measurement);

            Assert.Single(context.Store.GetMeasurements(TestContext.InstanceKey));
            context.ChangeService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Title_Change_Should_Register_Modified_Change()
        {
            var context = new TestContext();
            var measurement = CreateMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            measurement.Title = "Updated";

            context.ChangeService.Verify(service => service.MarkModified(measurement, It.Is<ViewportMeasurementViewModel>(original => original.Id == measurement.Id && original.Title == "Original"), TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
        }

        [Fact]
        public void Create_Should_Register_Angle_In_The_Same_Session_Store()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateAngleMeasurement();

            context.Store.Create(TestContext.InstanceKey, measurement);

            Assert.Same(measurement, Assert.Single(context.Store.GetMeasurements(TestContext.InstanceKey)));
            Assert.Equal(AngleMeasurementMode.Inner, measurement.AngleMode);
            Assert.Equal(AngleMeasurementMode.Inner, Assert.IsType<AngleMeasurementData>(measurement.ToChangeData().Data).AngleMode);
            context.ChangeService.Verify(service => service.MarkCreated(measurement, TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
        }

        [Fact]
        public void Angle_Title_Change_Should_Keep_Angle_Type_And_Original_Payload()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateAngleMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            measurement.Title = "Updated angle";

            context.ChangeService.Verify(service => service.MarkModified(measurement, It.Is<ViewportMeasurementViewModel>(original => original.Id == measurement.Id && original.MeasurementType == MeasurementType.Angle && original.Title == "Original" && original.ToChangeData().Data is AngleMeasurementData), TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
        }

        [Fact]
        public void Angle_Mode_Change_Should_Register_Modified_With_Stable_Identity_And_Original_Mode()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateAngleMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            measurement.AngleMode = AngleMeasurementMode.Reflex;

            context.ChangeService.Verify(service => service.MarkModified(measurement, It.Is<ViewportMeasurementViewModel>(original => original.Id == measurement.Id && original.AngleMode == AngleMeasurementMode.Inner), TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
            Assert.Equal(AngleMeasurementMode.Reflex, Assert.IsType<AngleMeasurementData>(measurement.ToChangeData().Data).AngleMode);
        }

        [Fact]
        public void Setting_The_Current_Angle_Mode_Should_Not_Register_Another_Change()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateAngleMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            measurement.AngleMode = AngleMeasurementMode.Inner;

            context.ChangeService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Angle_Mode_Change_Back_To_Inner_Should_Register_Modified_From_Reflex_Original()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateAngleMeasurement();
            measurement.AngleMode = AngleMeasurementMode.Reflex;
            context.Store.Load(TestContext.InstanceKey, measurement);

            measurement.AngleMode = AngleMeasurementMode.Inner;

            context.ChangeService.Verify(service => service.MarkModified(measurement, It.Is<ViewportMeasurementViewModel>(original => original.Id == measurement.Id && original.AngleMode == AngleMeasurementMode.Reflex), TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
            Assert.Equal(AngleMeasurementMode.Inner, Assert.IsType<AngleMeasurementData>(measurement.ToChangeData().Data).AngleMode);
        }

        [Fact]
        public void Delete_Should_Register_Angle_In_The_Same_Session_Store()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateAngleMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            bool removed = context.Store.Delete(TestContext.InstanceKey, measurement);

            Assert.True(removed);
            Assert.Empty(context.Store.GetMeasurements(TestContext.InstanceKey));
            context.ChangeService.Verify(service => service.MarkDeleted(measurement, TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
        }

        [Fact]
        public void Delete_Should_Remove_Measurement_And_Register_Deleted_Change()
        {
            var context = new TestContext();
            var measurement = CreateMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            bool removed = context.Store.Delete(TestContext.InstanceKey, measurement);

            Assert.True(removed);
            Assert.Empty(context.Store.GetMeasurements(TestContext.InstanceKey));
            context.ChangeService.Verify(service => service.MarkDeleted(measurement, TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
        }

        [Fact]
        public void Create_And_Geometry_Change_Should_Register_Rectangle_Changes()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateRectangleMeasurement();

            context.Store.Create(TestContext.InstanceKey, measurement);
            measurement.SetRectangleGeometry(new RectangleMeasurementData { Center = new Point2D { X = 10, Y = 20 }, Width = 30, Height = 40, RotationDegrees = 210 });

            Assert.Same(measurement, Assert.Single(context.Store.GetMeasurements(TestContext.InstanceKey)));
            context.ChangeService.Verify(service => service.MarkCreated(measurement, TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
            context.ChangeService.Verify(service => service.MarkModified(measurement, It.Is<ViewportMeasurementViewModel>(original => original.Id == measurement.Id && Assert.IsType<RectangleMeasurementData>(original.ToChangeData().Data).Center.X == 3 && Assert.IsType<RectangleMeasurementData>(original.ToChangeData().Data).RotationDegrees == 0), TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
            RectangleMeasurementData changed = Assert.IsType<RectangleMeasurementData>(measurement.ToChangeData().Data);
            Assert.Equal(30, changed.RotationDegrees);
            Assert.Equal(10, changed.Center.X);
        }

        [Fact]
        public void Loaded_Rectangle_Geometry_Change_Should_Register_Modified_From_Persisted_Original()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateRectangleMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            measurement.SetRectangleGeometry(new RectangleMeasurementData { Center = new Point2D { X = 10, Y = 20 }, Width = 30, Height = 40, RotationDegrees = 45 });

            context.ChangeService.Verify(service => service.MarkModified(measurement, It.Is<ViewportMeasurementViewModel>(original => original.Id == measurement.Id && Assert.IsType<RectangleMeasurementData>(original.ToChangeData().Data).Center.X == 3 && Assert.IsType<RectangleMeasurementData>(original.ToChangeData().Data).RotationDegrees == 0), TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
        }

        [Fact]
        public void Loaded_Rectangle_Delete_Should_Register_Deleted_With_Persisted_Geometry()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateRectangleMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            Assert.True(context.Store.Delete(TestContext.InstanceKey, measurement));

            Assert.Empty(context.Store.GetMeasurements(TestContext.InstanceKey));
            context.ChangeService.Verify(service => service.MarkDeleted(It.Is<ViewportMeasurementViewModel>(deleted => deleted.Id == measurement.Id && Assert.IsType<RectangleMeasurementData>(deleted.ToChangeData().Data).Center.X == 3), TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
        }

        [Fact]
        public void Invalid_Rectangle_Geometry_Should_Not_Register_A_Change_Or_Replace_Geometry()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateRectangleMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            Assert.Throws<ArgumentException>(() => measurement.SetRectangleGeometry(new RectangleMeasurementData { Center = new Point2D { X = 10, Y = 20 }, Width = 0, Height = 40 }));

            Assert.Equal(3, measurement.RectangleData!.Center.X);
            context.ChangeService.VerifyNoOtherCalls();
        }

        [Fact]
        public void Created_Then_Deleted_Rectangle_Should_Use_Existing_Store_Change_Path()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel measurement = CreateRectangleMeasurement();
            context.Store.Create(TestContext.InstanceKey, measurement);

            Assert.True(context.Store.Delete(TestContext.InstanceKey, measurement));

            Assert.Empty(context.Store.GetMeasurements(TestContext.InstanceKey));
            context.ChangeService.Verify(service => service.MarkCreated(measurement, TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
            context.ChangeService.Verify(service => service.MarkDeleted(measurement, TestContext.InstanceKey.StudyInstanceUid, TestContext.InstanceKey.SeriesInstanceUid, TestContext.InstanceKey.SopInstanceUid, TestContext.InstanceKey.FrameIndex), Times.Once);
        }

        [Fact]
        public void Discard_And_Reload_Should_Restore_Original_Rectangle_Geometry()
        {
            var context = new TestContext();
            ViewportMeasurementViewModel original = CreateRectangleMeasurement();
            context.Store.Load(TestContext.InstanceKey, original);
            original.SetRectangleGeometry(new RectangleMeasurementData { Center = new Point2D { X = 20, Y = 30 }, Width = 50, Height = 60, RotationDegrees = 45 });

            context.Store.Clear();
            ViewportMeasurementViewModel reloaded = ViewportMeasurementViewModel.CreateLoadedRectangle(original.Id, CreateRectangleData(), original.Title, original.Description, original.CreatedAtUtc, original.ModifiedAtUtc);
            context.Store.Load(TestContext.InstanceKey, reloaded);

            RectangleMeasurementData geometry = reloaded.RectangleData ?? throw new InvalidOperationException("The original rectangle geometry was not restored.");
            Assert.Equal(3, geometry.Center.X);
            Assert.Equal(4, geometry.Center.Y);
            Assert.Equal(5, geometry.Width);
            Assert.Equal(6, geometry.Height);
            Assert.Equal(0, geometry.RotationDegrees);
            Assert.Same(reloaded, Assert.Single(context.Store.GetMeasurements(TestContext.InstanceKey)));
        }

        [Fact]
        public void Clear_Should_Unsubscribe_Loaded_Measurements()
        {
            var context = new TestContext();
            var measurement = CreateMeasurement();
            context.Store.Load(TestContext.InstanceKey, measurement);

            context.Store.Clear();
            measurement.Title = "Updated";

            context.ChangeService.VerifyNoOtherCalls();
            Assert.Empty(context.Store.GetMeasurements(TestContext.InstanceKey));
        }

        private static ViewportMeasurementViewModel CreateMeasurement()
        {
            var measurement = new ViewportMeasurementViewModel(1, 2) { Title = "Original" };
            measurement.Complete(3, 4);
            return measurement;
        }

        private static ViewportMeasurementViewModel CreateAngleMeasurement()
        {
            var measurement = ViewportMeasurementViewModel.CreateNewAngle(new Point2D { X = 1, Y = 2 });
            measurement.SetVertex(new Point2D { X = 3, Y = 4 });
            measurement.Complete(5, 6);
            measurement.Title = "Original";
            return measurement;
        }

        private static ViewportMeasurementViewModel CreateRectangleMeasurement() => ViewportMeasurementViewModel.CreateLoadedRectangle(Guid.NewGuid(), CreateRectangleData(), "Rectangle", "Original", DateTime.UtcNow, null);

        private static RectangleMeasurementData CreateRectangleData() => new() { Center = new Point2D { X = 3, Y = 4 }, Width = 5, Height = 6, RotationDegrees = 0 };

        private sealed class TestContext
        {
            internal static readonly ImagingMeasurementInstanceKey InstanceKey = new("1.2.3", "1.2.3.4", "1.2.3.4.5");

            internal TestContext()
            {
                ChangeService = new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict);
                ChangeService.Setup(service => service.MarkCreated(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()));
                ChangeService.Setup(service => service.MarkModified(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()));
                ChangeService.Setup(service => service.MarkDeleted(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()));
                ChangeService.Setup(service => service.CreateLoadedMeasurement(It.IsAny<Guid>(), It.IsAny<MeasurementType>(), It.IsAny<MeasurementData>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>())).Returns((Guid id, MeasurementType type, MeasurementData data, string? title, string? description, DateTime createdAt, DateTime? modifiedAt) => ViewportMeasurementViewModel.CreateLoaded(id, type, data, title, description, createdAt, modifiedAt));
                Store = new ImagingMeasurementSessionStore(ChangeService.Object);
            }

            internal Mock<IImagingMeasurementChangeService> ChangeService { get; }
            internal ImagingMeasurementSessionStore Store { get; }
        }
    }
}
