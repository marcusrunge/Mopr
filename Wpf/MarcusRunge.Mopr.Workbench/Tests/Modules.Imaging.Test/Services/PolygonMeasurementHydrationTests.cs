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
    public sealed class PolygonMeasurementHydrationTests
    {
        [Fact]
        public async Task HydrateAsync_Should_Load_Polygon_Into_Exact_Instance_And_Frame_Without_Creating_Change()
        {
            Guid entityId = Guid.NewGuid();
            PolygonMeasurementData data = CreatePolygon((1, 2), (8, 2), (9, 7), (4, 10), (0, 6));
            LoadedImagingMeasurement persisted = new(entityId, "study", "series", "instance", MeasurementType.Polygon, data, "Polygon", "Loaded polygon", 7, DateTime.UtcNow, null, null, 3);
            var application = new Mock<IImagingSessionApplicationService>(MockBehavior.Strict);
            application.Setup(service => service.LoadMeasurementsAsync("study", It.IsAny<CancellationToken>())).ReturnsAsync([persisted]);
            ViewportMeasurementViewModel viewModel = ViewportMeasurementViewModel.CreateLoadedPolygon(entityId, data, persisted.Title, persisted.Description, persisted.CreatedAtUtc, persisted.ModifiedAtUtc);
            var changeService = new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict);
            changeService.Setup(service => service.CreateLoadedMeasurement(entityId, MeasurementType.Polygon, data, persisted.Title, persisted.Description, persisted.CreatedAtUtc, persisted.ModifiedAtUtc)).Returns(viewModel);
            var sessionStore = new Mock<IImagingMeasurementSessionStore>(MockBehavior.Strict);
            sessionStore.Setup(store => store.Clear());
            sessionStore.Setup(store => store.Load(It.IsAny<ImagingMeasurementInstanceKey>(), viewModel));
            var applicationRoot = new Mock<IApplication>(MockBehavior.Strict);
            applicationRoot.SetupGet(service => service.ImagingSession).Returns(application.Object);
            var service = new ImagingMeasurementHydrationService(applicationRoot.Object, changeService.Object, sessionStore.Object);

            await service.HydrateAsync("study", TestContext.Current.CancellationToken);

            sessionStore.Verify(store => store.Load(It.Is<ImagingMeasurementInstanceKey>(key => key.StudyInstanceUid == "study" && key.SeriesInstanceUid == "series" && key.SopInstanceUid == "instance" && key.FrameIndex == 3), viewModel), Times.Once);
            changeService.Verify(service => service.CreateLoadedMeasurement(entityId, MeasurementType.Polygon, data, persisted.Title, persisted.Description, persisted.CreatedAtUtc, persisted.ModifiedAtUtc), Times.Once);
        }

        private static PolygonMeasurementData CreatePolygon(params (double X, double Y)[] points) => new() { Points = [.. points.Select(point => new Point2D { X = point.X, Y = point.Y })] };
    }
}
