using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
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
