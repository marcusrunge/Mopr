using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System;
using System.Collections.Generic;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class PolygonEditSessionTests
    {
        [Fact]
        public void Cancel_Should_Restore_Original_Points()
        {
            ViewportMeasurementViewModel measurement = Create();
            measurement.BeginPolygonEdit();
            measurement.UpdatePolygonEdit(CreateData((2, 2), (6, 2), (2, 6)));
            measurement.CancelPolygonEdit();
            Assert.Equal(0, measurement.PolygonData!.Points[0].X);
            Assert.False(measurement.IsPolygonEditing);
        }

        [Fact]
        public void Complete_Should_Report_Only_Real_Changes()
        {
            ViewportMeasurementViewModel measurement = Create();
            measurement.BeginPolygonEdit();
            measurement.UpdatePolygonEdit(CreateData((0, 0), (4, 0), (0, 4)));
            Assert.False(measurement.CompletePolygonEdit());
            measurement.BeginPolygonEdit();
            measurement.UpdatePolygonEdit(CreateData((1, 1), (5, 1), (1, 5)));
            Assert.True(measurement.CompletePolygonEdit());
        }

        private static ViewportMeasurementViewModel Create() => ViewportMeasurementViewModel.CreateLoadedPolygon(Guid.NewGuid(), CreateData((0, 0), (4, 0), (0, 4)), null, null, DateTime.UtcNow, null);
        private static PolygonMeasurementData CreateData(params (double X, double Y)[] points)
        {
            var data = new PolygonMeasurementData { Points = new List<Point2D>() };
            foreach ((double x, double y) in points) data.Points.Add(new Point2D { X = x, Y = y });
            return data;
        }
    }
}
