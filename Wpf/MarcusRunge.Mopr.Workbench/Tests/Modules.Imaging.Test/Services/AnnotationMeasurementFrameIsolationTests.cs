using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Moq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Services
{
    public sealed class AnnotationMeasurementFrameIsolationTests
    {
        [Fact]
        public void Annotations_Should_Remain_Isolated_By_Frame_And_Shared_By_Equivalent_Key()
        {
            var store = new ImagingMeasurementSessionStore(new Mock<IImagingMeasurementChangeService>(MockBehavior.Strict).Object);
            var frameZeroKey = new ImagingMeasurementInstanceKey("study", "series", "instance", 0);
            var frameThreeKey = new ImagingMeasurementInstanceKey("study", "series", "instance", 3);
            ViewportMeasurementViewModel frameZero = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = 10, Y = 20 }, "Frame zero");
            ViewportMeasurementViewModel frameThree = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = 30, Y = 40 }, "Frame three");

            store.Load(frameZeroKey, frameZero);
            store.Load(frameThreeKey, frameThree);

            Assert.Same(frameZero, Assert.Single(store.GetMeasurements(frameZeroKey)));
            Assert.Same(frameThree, Assert.Single(store.GetMeasurements(frameThreeKey)));
            Assert.Same(store.GetMeasurements(frameThreeKey), store.GetMeasurements(new ImagingMeasurementInstanceKey("study", "series", "instance", 3)));
            Assert.NotSame(store.GetMeasurements(frameZeroKey), store.GetMeasurements(frameThreeKey));
        }
    }
}
