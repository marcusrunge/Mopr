using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Moq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class RectangleMeasurementBindingTests
    {
        [Fact]
        public void Same_Instance_Viewports_Should_Share_Rectangle_And_Keep_Image_Geometry_When_Transformed()
        {
            var instanceKey = new ImagingMeasurementInstanceKey("Study", "Series", "1.2.3", 0);
            var changeService = new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict);
            changeService.Setup(service => service.MarkCreated(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()));
            var store = new ImagingMeasurementSessionStore(changeService.Object);
            var series = new SeriesInfo("Series", "CT", "Synchronized viewports", string.Empty, 1, "Study");
            var resolver = new Mock<IImagingMeasurementInstanceResolver>(MockBehavior.Strict);
            resolver.Setup(service => service.Resolve(series, "image.dcm", 0)).Returns(instanceKey);
            var first = new ViewportTileViewModel("First", "First", store, resolver.Object);
            var second = new ViewportTileViewModel("Second", "Second", store, resolver.Object);
            first.SetImagePositions(series, [new DicomImagePosition("image.dcm", "1.2.3", 0, 1)]);
            second.SetImagePositions(series, [new DicomImagePosition("image.dcm", "1.2.3", 0, 1)]);
            first.SetActiveMeasurementType(MeasurementType.Rectangle);

            first.BeginOrCompleteMeasurement(20, 30);
            first.BeginOrCompleteMeasurement(60, 70);

            Assert.Same(first.Measurements, second.Measurements);
            ViewportMeasurementViewModel rectangle = Assert.Single(first.Measurements);
            Assert.Same(rectangle, Assert.Single(second.Measurements));
            RectangleMeasurementData beforeTransform = rectangle.RectangleData!;
            second.SelectMeasurement(rectangle);
            Assert.True(rectangle.IsSelected);
            first.RotateRight();
            first.FlipHorizontal();
            first.FlipVertical();
            first.SetZoomAndPan(2, 13, -7);
            RectangleMeasurementData afterTransform = rectangle.RectangleData!;
            Assert.Equal(beforeTransform.Center.X, afterTransform.Center.X);
            Assert.Equal(beforeTransform.Center.Y, afterTransform.Center.Y);
            Assert.Equal(beforeTransform.Width, afterTransform.Width);
            Assert.Equal(beforeTransform.Height, afterTransform.Height);
            Assert.Equal(beforeTransform.RotationDegrees, afterTransform.RotationDegrees);
            Assert.Same(rectangle, Assert.Single(second.Measurements));
            changeService.Verify(service => service.MarkCreated(rectangle, instanceKey.StudyInstanceUid, instanceKey.SeriesInstanceUid, instanceKey.SopInstanceUid, instanceKey.FrameIndex), Times.Once);
            changeService.Verify(service => service.MarkModified(It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<ViewportMeasurementViewModel>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()), Times.Never);
            changeService.VerifyNoOtherCalls();
            resolver.Verify(service => service.Resolve(series, "image.dcm", 0), Times.Exactly(2));
            resolver.VerifyNoOtherCalls();
        }
    }
}