using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Moq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Services
{
    public sealed class ImagingMeasurementFrameIsolationTests
    {
        [Fact]
        public void SessionStore_Should_Keep_Measurements_Of_One_Sop_Instance_Separated_By_Frame()
        {
            var changeService = new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict);
            var store = new ImagingMeasurementSessionStore(changeService.Object);
            var frameZeroKey = new ImagingMeasurementInstanceKey("study", "series", "instance", 0);
            var frameOneKey = new ImagingMeasurementInstanceKey("study", "series", "instance", 1);
            var frameZeroMeasurement = CreateMeasurement(1, 2, 3, 4);
            var frameOneMeasurement = CreateMeasurement(5, 6, 7, 8);

            store.Load(frameZeroKey, frameZeroMeasurement);
            store.Load(frameOneKey, frameOneMeasurement);

            Assert.Same(frameZeroMeasurement, Assert.Single(store.GetMeasurements(frameZeroKey)));
            Assert.Same(frameOneMeasurement, Assert.Single(store.GetMeasurements(frameOneKey)));
            Assert.NotSame(store.GetMeasurements(frameZeroKey), store.GetMeasurements(frameOneKey));
        }

        [Fact]
        public void RectangleMeasurements_Should_Remain_Isolated_By_Frame_And_Shared_By_Same_Key()
        {
            var store = new ImagingMeasurementSessionStore(new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict).Object);
            var frameZeroKey = new ImagingMeasurementInstanceKey("study", "series", "instance", 0);
            var frameOneKey = new ImagingMeasurementInstanceKey("study", "series", "instance", 1);
            ViewportMeasurementViewModel frameZeroRectangle = CreateRectangle(1, 2, 3, 4);
            ViewportMeasurementViewModel frameOneRectangle = CreateRectangle(5, 6, 7, 8);

            store.Load(frameZeroKey, frameZeroRectangle);
            store.Load(frameOneKey, frameOneRectangle);

            Assert.Same(frameZeroRectangle, Assert.Single(store.GetMeasurements(frameZeroKey)));
            Assert.Same(frameOneRectangle, Assert.Single(store.GetMeasurements(frameOneKey)));
            Assert.Same(store.GetMeasurements(frameZeroKey), store.GetMeasurements(new ImagingMeasurementInstanceKey("study", "series", "instance", 0)));
            Assert.NotSame(store.GetMeasurements(frameZeroKey), store.GetMeasurements(frameOneKey));
        }

        [Fact]
        public void InstanceKey_Should_Reject_Negative_Frame_Index() => Assert.Throws<ArgumentOutOfRangeException>(() => new ImagingMeasurementInstanceKey("study", "series", "instance", -1));

        private static ViewportMeasurementViewModel CreateRectangle(double centerX, double centerY, double width, double height) => ViewportMeasurementViewModel.CreateLoadedRectangle(Guid.NewGuid(), new RectangleMeasurementData { Center = new Point2D { X = centerX, Y = centerY }, Width = width, Height = height }, null, null, DateTime.UtcNow, null);

        private static ViewportMeasurementViewModel CreateMeasurement(double startX, double startY, double endX, double endY)
        {
            var measurement = new ViewportMeasurementViewModel(startX, startY);
            measurement.Complete(endX, endY);
            return measurement;
        }
    }
}
