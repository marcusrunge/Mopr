using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System;
using System.Collections.Generic;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class PolygonIntegrationRegressionTests
    {
        [Fact]
        public void Frame_Context_Should_Update_Polygon_Statistics_And_Physical_Measurements()
        {
            ViewportMeasurementViewModel measurement = Create(3);
            DicomImageFrame frame = new("test.dcm", "1.2.3", 3, 5, 2, 2, [1, 2, 3, 4], null, null, "MONOCHROME2", "CT") { PixelSpacingX = 2, PixelSpacingY = 3 };
            measurement.SetDicomFrameContext(frame);
            Assert.Equal(3, measurement.FrameIndex);
            Assert.Equal(4, measurement.PolygonPixelCount);
            Assert.Equal(24, measurement.PolygonArea, 10);
            Assert.Equal(20, measurement.PolygonPerimeter, 10);
            Assert.Equal(1, measurement.PolygonMinimum);
            Assert.Equal(4, measurement.PolygonMaximum);
            Assert.Equal(2.5, measurement.PolygonAverage);
        }

        [Fact]
        public void Different_Frame_Should_Not_Reuse_Previous_Pixel_Statistics()
        {
            ViewportMeasurementViewModel measurement = Create(0);
            measurement.SetDicomFrameContext(new DicomImageFrame("a.dcm", "1", 0, 2, 2, 2, [1, 1, 1, 1], null, null, "MONOCHROME2", "CT"));
            Assert.Equal(1, measurement.PolygonAverage);
            measurement.SetDicomFrameContext(new DicomImageFrame("a.dcm", "1", 1, 2, 2, 2, [9, 9, 9, 9], null, null, "MONOCHROME2", "CT"));
            Assert.Equal(1, measurement.FrameIndex);
            Assert.Equal(9, measurement.PolygonAverage);
        }

        [Fact]
        public void Loaded_Polygon_Should_Preserve_Entity_And_Point_Order()
        {
            Guid id = Guid.NewGuid();
            PolygonMeasurementData data = CreateData();
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoadedPolygon(id, data, "title", "description", DateTime.UtcNow, null);
            Assert.Equal(id, measurement.Id);
            Assert.Equal(3, measurement.PolygonData!.Points.Count);
            Assert.Equal(2, measurement.PolygonData.Points[1].X);
            Assert.Equal(0, measurement.PolygonData.Points[2].X);
        }

        private static ViewportMeasurementViewModel Create(int frameIndex)
        {
            ViewportMeasurementViewModel measurement = ViewportMeasurementViewModel.CreateLoadedPolygon(Guid.NewGuid(), CreateData(), null, null, DateTime.UtcNow, null);
            return measurement;
        }

        private static PolygonMeasurementData CreateData() => new() { Points = new List<Point2D> { new() { X = 0, Y = 0 }, new() { X = 2, Y = 0 }, new() { X = 0, Y = 2 } } };
    }
}
