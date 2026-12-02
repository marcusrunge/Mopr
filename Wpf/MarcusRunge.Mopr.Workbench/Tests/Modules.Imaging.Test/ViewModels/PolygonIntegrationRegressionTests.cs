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
            ViewportMeasurementViewModel measurement = Create();

            DicomImageFrame frame = new(
                "test.dcm",
                "1.2.3",
                3,
                5,
                2,
                2,
                [1, 2, 3, 4],
                null,
                null,
                "MONOCHROME2",
                "CT")
            {
                PixelSpacingX = 2,
                PixelSpacingY = 3
            };

            measurement.SetDicomFrameContext(frame);

            Assert.Equal(3, measurement.FrameIndex);

            // The pixel centers (0.5, 0.5), (1.5, 0.5), and (0.5, 1.5)
            // are inside the triangle or on its contour.
            Assert.Equal(3, measurement.PolygonPixelCount);

            // The triangle area is 2 px². Anisotropic pixel spacing scales it
            // by 2 mm × 3 mm, resulting in 12 mm².
            Assert.Equal(12, measurement.PolygonArea, 10);

            // The physical edge lengths are 4 mm, 6 mm, and sqrt(52) mm.
            Assert.Equal(10 + Math.Sqrt(52), measurement.PolygonPerimeter, 10);

            Assert.Equal(1, measurement.PolygonMinimum);
            Assert.Equal(3, measurement.PolygonMaximum);
            Assert.Equal(2, measurement.PolygonAverage);
        }

        [Fact]
        public void Different_Frame_Should_Not_Reuse_Previous_Pixel_Statistics()
        {
            ViewportMeasurementViewModel measurement = Create();

            measurement.SetDicomFrameContext(
                new DicomImageFrame(
                    "a.dcm",
                    "1",
                    0,
                    2,
                    2,
                    2,
                    [1, 1, 1, 1],
                    null,
                    null,
                    "MONOCHROME2",
                    "CT"));

            Assert.Equal(0, measurement.FrameIndex);
            Assert.Equal(3, measurement.PolygonPixelCount);
            Assert.Equal(1, measurement.PolygonAverage);

            measurement.SetDicomFrameContext(
                new DicomImageFrame(
                    "a.dcm",
                    "1",
                    1,
                    2,
                    2,
                    2,
                    [9, 9, 9, 9],
                    null,
                    null,
                    "MONOCHROME2",
                    "CT"));

            Assert.Equal(1, measurement.FrameIndex);
            Assert.Equal(3, measurement.PolygonPixelCount);
            Assert.Equal(9, measurement.PolygonAverage);
        }

        [Fact]
        public void Loaded_Polygon_Should_Preserve_Entity_And_Point_Order()
        {
            Guid id = Guid.NewGuid();
            PolygonMeasurementData data = CreateData();

            ViewportMeasurementViewModel measurement =
                ViewportMeasurementViewModel.CreateLoadedPolygon(
                    id,
                    data,
                    "title",
                    "description",
                    DateTime.UtcNow,
                    null);

            Assert.Equal(id, measurement.Id);
            Assert.Equal(3, measurement.PolygonData!.Points.Count);

            Assert.Equal(0, measurement.PolygonData.Points[0].X);
            Assert.Equal(0, measurement.PolygonData.Points[0].Y);

            Assert.Equal(2, measurement.PolygonData.Points[1].X);
            Assert.Equal(0, measurement.PolygonData.Points[1].Y);

            Assert.Equal(0, measurement.PolygonData.Points[2].X);
            Assert.Equal(2, measurement.PolygonData.Points[2].Y);
        }

        private static ViewportMeasurementViewModel Create() =>
            ViewportMeasurementViewModel.CreateLoadedPolygon(
                Guid.NewGuid(),
                CreateData(),
                null,
                null,
                DateTime.UtcNow,
                null);

        private static PolygonMeasurementData CreateData() =>
            new()
            {
                Points =
                [
                    new Point2D { X = 0, Y = 0 },
                    new Point2D { X = 2, Y = 0 },
                    new Point2D { X = 0, Y = 2 }
                ]
            };
    }
}