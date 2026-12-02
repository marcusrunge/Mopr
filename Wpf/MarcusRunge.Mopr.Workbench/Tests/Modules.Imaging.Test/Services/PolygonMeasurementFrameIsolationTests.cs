using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Moq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Services
{
    public sealed class PolygonMeasurementFrameIsolationTests
    {
        [Fact]
        public void Polygon_Measurements_Should_Remain_Isolated_By_Frame_And_Shared_By_Equivalent_Key()
        {
            var store = new ImagingMeasurementSessionStore(new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict).Object);
            var frameZeroKey = new ImagingMeasurementInstanceKey("study", "series", "instance", 0);
            var frameThreeKey = new ImagingMeasurementInstanceKey("study", "series", "instance", 3);
            ViewportMeasurementViewModel frameZero = CreatePolygon((0, 0), (4, 0), (0, 4));
            ViewportMeasurementViewModel frameThree = CreatePolygon((10, 10), (15, 10), (12, 16));

            store.Load(frameZeroKey, frameZero);
            store.Load(frameThreeKey, frameThree);

            Assert.Same(frameZero, Assert.Single(store.GetMeasurements(frameZeroKey)));
            Assert.Same(frameThree, Assert.Single(store.GetMeasurements(frameThreeKey)));
            Assert.Same(store.GetMeasurements(frameThreeKey), store.GetMeasurements(new ImagingMeasurementInstanceKey("study", "series", "instance", 3)));
            Assert.NotSame(store.GetMeasurements(frameZeroKey), store.GetMeasurements(frameThreeKey));
        }

        private static ViewportMeasurementViewModel CreatePolygon(params (double X, double Y)[] points) => ViewportMeasurementViewModel.CreateLoadedPolygon(Guid.NewGuid(), new PolygonMeasurementData { Points = [.. points.Select(point => new Point2D { X = point.X, Y = point.Y })] }, null, null, DateTime.UtcNow, null);
    }
}
