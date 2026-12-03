using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.Imaging;
using Moq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Services
{
    public sealed class ImagingMeasurementHydrationServiceTests
    {
        [Fact]
        public async Task HydrateAsync_Should_Load_Supported_Measurement_Without_Creating_Change()
        {
            var context = new TestContext();

            await context.Service.HydrateAsync(TestContext.StudyInstanceUid, Xunit.TestContext.Current.CancellationToken);

            context.SessionStore.Verify(store => store.Clear(), Times.Once);
            context.SessionStore.Verify(store => store.Load(It.Is<ImagingMeasurementInstanceKey>(key => key.SopInstanceUid == TestContext.SopInstanceUid), context.ViewModel), Times.Once);
            context.ChangeService.Verify(service => service.CreateLoadedMeasurement(context.PersistedMeasurement.EntityId, MeasurementType.Length, context.PersistedMeasurement.Data, "Length", "Loaded", context.PersistedMeasurement.CreatedAtUtc, context.PersistedMeasurement.ModifiedAtUtc), Times.Once);
            context.SessionStore.Verify(store => store.Load(It.Is<ImagingMeasurementInstanceKey>(key => key.FrameIndex == 12), context.ViewModel), Times.Once);
        }

        [Fact]
        public async Task HydrateAsync_Should_Preserve_Angle_Identity_And_Fields_Without_Registering_Change()
        {
            var data = new AngleMeasurementData { Point1 = new Point2D { X = 1, Y = 2 }, Vertex = new Point2D { X = 3, Y = 4 }, Point2 = new Point2D { X = 5, Y = 6 }, AngleMode = AngleMeasurementMode.Reflex };
            var context = new TestContext(MeasurementType.Angle, data);

            await context.Service.HydrateAsync(TestContext.StudyInstanceUid, Xunit.TestContext.Current.CancellationToken);

            Assert.Equal(context.PersistedMeasurement.EntityId, context.ViewModel.Id);
            Assert.Equal(MeasurementType.Angle, context.ViewModel.MeasurementType);
            Assert.Equal(AngleMeasurementMode.Reflex, context.ViewModel.AngleMode);
            Assert.Equal(data.Point1.X, context.ViewModel.Point1ImageX);
            Assert.Equal(data.Vertex.X, context.ViewModel.VertexImageX);
            Assert.Equal(data.Point2.X, context.ViewModel.Point2ImageX);
            Assert.Equal("Length", context.ViewModel.Title);
            Assert.Equal("Loaded", context.ViewModel.Description);
            Assert.Equal(context.PersistedMeasurement.CreatedAtUtc, context.ViewModel.CreatedAtUtc);
            Assert.Equal(context.PersistedMeasurement.ModifiedAtUtc, context.ViewModel.ModifiedAtUtc);
            context.ChangeService.Verify(service => service.CreateLoadedMeasurement(context.PersistedMeasurement.EntityId, MeasurementType.Angle, data, "Length", "Loaded", context.PersistedMeasurement.CreatedAtUtc, context.PersistedMeasurement.ModifiedAtUtc), Times.Once);
        }

        [Fact]
        public async Task HydrateAsync_Should_Preserve_Rectangle_Identity_Geometry_Metadata_And_Frame_Without_Change()
        {
            var data = new RectangleMeasurementData { Center = new Point2D { X = 10, Y = 20 }, Width = 30, Height = 40, RotationDegrees = -90 };
            var context = new TestContext(MeasurementType.Rectangle, data);

            await context.Service.HydrateAsync(TestContext.StudyInstanceUid, Xunit.TestContext.Current.CancellationToken);

            RectangleMeasurementData loaded = context.ViewModel.RectangleData ?? throw new InvalidOperationException("Rectangle geometry was not hydrated.");
            Assert.Equal(context.PersistedMeasurement.EntityId, context.ViewModel.Id);
            Assert.Equal(MeasurementType.Rectangle, context.ViewModel.MeasurementType);
            Assert.Equal(data.Center.X, loaded.Center.X);
            Assert.Equal(data.Center.Y, loaded.Center.Y);
            Assert.Equal(data.Width, loaded.Width);
            Assert.Equal(data.Height, loaded.Height);
            Assert.Equal(90, loaded.RotationDegrees);
            Assert.Equal("Length", context.ViewModel.Title);
            Assert.Equal("Loaded", context.ViewModel.Description);
            Assert.Equal(context.PersistedMeasurement.CreatedAtUtc, context.ViewModel.CreatedAtUtc);
            Assert.Equal(context.PersistedMeasurement.ModifiedAtUtc, context.ViewModel.ModifiedAtUtc);
            context.ChangeService.Verify(service => service.CreateLoadedMeasurement(context.PersistedMeasurement.EntityId, MeasurementType.Rectangle, It.Is<RectangleMeasurementData>(rectangle => rectangle.RotationDegrees == 90), "Length", "Loaded", context.PersistedMeasurement.CreatedAtUtc, context.PersistedMeasurement.ModifiedAtUtc), Times.Once);
            context.SessionStore.Verify(store => store.Load(It.Is<ImagingMeasurementInstanceKey>(key => key.FrameIndex == 12 && key.StudyInstanceUid == TestContext.StudyInstanceUid && key.SeriesInstanceUid == TestContext.SeriesInstanceUid && key.SopInstanceUid == TestContext.SopInstanceUid), context.ViewModel), Times.Once);
            context.ChangeService.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task HydrateAsync_Should_Reject_Invalid_Rectangle_Without_Clearing_Current_State()
        {
            var context = new TestContext(MeasurementType.Rectangle, new RectangleMeasurementData { Center = new Point2D { X = 1, Y = 2 }, Width = 0, Height = 4 });

            await Assert.ThrowsAsync<ArgumentException>(() => context.Service.HydrateAsync(TestContext.StudyInstanceUid, Xunit.TestContext.Current.CancellationToken));

            context.SessionStore.Verify(store => store.Clear(), Times.Never);
            context.SessionStore.Verify(store => store.Load(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Never);
        }

        [Fact]
        public async Task HydrateAsync_Should_Not_Clear_Current_State_When_Payload_Is_Unsupported()
        {
            var context = new TestContext(MeasurementType.Angle, new LengthMeasurementData());

            await Assert.ThrowsAsync<NotSupportedException>(() => context.Service.HydrateAsync(TestContext.StudyInstanceUid, Xunit.TestContext.Current.CancellationToken));

            context.SessionStore.Verify(store => store.Clear(), Times.Never);
            context.SessionStore.Verify(store => store.Load(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()), Times.Never);
        }

        [Fact]
        public async Task HydrateAsync_Should_Load_Annotation_With_Frame_Binding_Without_Creating_Change()
        {
            var data = new AnnotationMeasurementData { Location = new Point2D { X = 25, Y = 50 }, Text = "Review required" };
            var context = new TestContext(MeasurementType.Annotation, data);

            await context.Service.HydrateAsync(TestContext.StudyInstanceUid, Xunit.TestContext.Current.CancellationToken);

            context.ChangeService.Verify(service => service.CreateLoadedMeasurement(context.PersistedMeasurement.EntityId, MeasurementType.Annotation, data, context.PersistedMeasurement.Title, context.PersistedMeasurement.Description, context.PersistedMeasurement.CreatedAtUtc, context.PersistedMeasurement.ModifiedAtUtc), Times.Once);
            context.SessionStore.Verify(store => store.Load(It.Is<ImagingMeasurementInstanceKey>(key => key.StudyInstanceUid == TestContext.StudyInstanceUid && key.SeriesInstanceUid == TestContext.SeriesInstanceUid && key.SopInstanceUid == TestContext.SopInstanceUid && key.FrameIndex == 12), context.ViewModel), Times.Once);
        }

        [Fact]
        public async Task HydrateAsync_Should_Propagate_Cancellation_Without_Clearing_Current_State()
        {
            var context = new TestContext();
            using var cancellationTokenSource = new CancellationTokenSource();
            cancellationTokenSource.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.Service.HydrateAsync(TestContext.StudyInstanceUid, cancellationTokenSource.Token));

            context.SessionStore.Verify(store => store.Clear(), Times.Never);
        }

        private sealed class TestContext
        {
            internal const string SeriesInstanceUid = "1.2.3.4";
            internal const string SopInstanceUid = "1.2.3.4.5";
            internal const string StudyInstanceUid = "1.2.3";

            internal TestContext(MeasurementType measurementType = MeasurementType.Length, MeasurementData? data = null)
            {
                data ??= new LengthMeasurementData { StartPoint = new Point2D { X = 1, Y = 2 }, EndPoint = new Point2D { X = 3, Y = 4 } };
                PersistedMeasurement = new LoadedImagingMeasurement(Guid.NewGuid(), StudyInstanceUid, SeriesInstanceUid, SopInstanceUid, measurementType, data, "Length", "Loaded", 1, DateTime.UtcNow.AddMinutes(-5), 1, DateTime.UtcNow, 12);
                var applicationService = new Mock<IImagingSessionApplicationService>();
                applicationService.Setup(service => service.LoadMeasurementsAsync(StudyInstanceUid, It.IsAny<CancellationToken>())).ReturnsAsync([PersistedMeasurement]);
                var application = new Mock<IApplication>();
                application.SetupGet(service => service.ImagingSession).Returns(applicationService.Object);
                ViewModel = measurementType switch
                {
                    MeasurementType.Length when data is LengthMeasurementData length => ViewportMeasurementViewModel.CreateLoadedLength(PersistedMeasurement.EntityId, length.StartPoint, length.EndPoint, null, null, PersistedMeasurement.Title, PersistedMeasurement.Description, PersistedMeasurement.CreatedAtUtc, PersistedMeasurement.ModifiedAtUtc),
                    MeasurementType.Angle when data is AngleMeasurementData angle => ViewportMeasurementViewModel.CreateLoadedAngle(PersistedMeasurement.EntityId, angle.Point1, angle.Vertex, angle.Point2, PersistedMeasurement.Title, PersistedMeasurement.Description, PersistedMeasurement.CreatedAtUtc, PersistedMeasurement.ModifiedAtUtc, angle.AngleMode),
                    MeasurementType.Rectangle when data is RectangleMeasurementData rectangle && rectangle.Center is not null && double.IsFinite(rectangle.Center.X) && double.IsFinite(rectangle.Center.Y) && double.IsFinite(rectangle.Width) && rectangle.Width > 0 && double.IsFinite(rectangle.Height) && rectangle.Height > 0 && double.IsFinite(rectangle.RotationDegrees) => ViewportMeasurementViewModel.CreateLoadedRectangle(PersistedMeasurement.EntityId, rectangle, PersistedMeasurement.Title, PersistedMeasurement.Description, PersistedMeasurement.CreatedAtUtc, PersistedMeasurement.ModifiedAtUtc),
                    MeasurementType.Annotation when data is AnnotationMeasurementData annotation => ViewportMeasurementViewModel.CreateLoadedAnnotation(PersistedMeasurement.EntityId, annotation, PersistedMeasurement.Title, PersistedMeasurement.Description, PersistedMeasurement.CreatedAtUtc, PersistedMeasurement.ModifiedAtUtc),
                    _ => new ViewportMeasurementViewModel(1, 2)
                };
                ChangeService = new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict);
                ChangeService.Setup(service => service.CreateLoadedMeasurement(It.IsAny<Guid>(), It.IsAny<MeasurementType>(), It.IsAny<MeasurementData>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<DateTime?>())).Returns(ViewModel);
                SessionStore = new Mock<IImagingMeasurementSessionStore>(MockBehavior.Strict);
                SessionStore.Setup(store => store.Clear());
                SessionStore.Setup(store => store.Load(It.IsAny<ImagingMeasurementInstanceKey>(), It.IsAny<ViewportMeasurementViewModel>()));
                Service = new ImagingMeasurementHydrationService(application.Object, ChangeService.Object, SessionStore.Object);
            }

            internal Mock<IImagingMeasurementChangeService> ChangeService { get; }
            internal LoadedImagingMeasurement PersistedMeasurement { get; }
            internal Mock<IImagingMeasurementSessionStore> SessionStore { get; }
            internal ImagingMeasurementHydrationService Service { get; }
            internal ViewportMeasurementViewModel ViewModel { get; }
        }
    }
}