using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using System;
using System.Collections.Generic;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class PolygonMeasurementDataTests
    {
        [Fact]
        public void Valid_Concave_Polygon_Should_Create_Defensive_Copy()
        {
            PolygonMeasurementData source = Create((0, 0), (4, 0), (2, 2), (4, 4), (0, 4));
            PolygonMeasurementData copy = source.CreateValidatedCopy();
            source.Points[0].X = 99;
            Assert.Equal(0, copy.Points[0].X);
            Assert.Equal(5, copy.Points.Count);
        }

        [Fact]
        public void Clockwise_Polygon_Should_Be_Valid() => Assert.Equal(3, Create((0, 0), (0, 2), (2, 0)).CreateValidatedCopy().Points.Count);

        [Theory]
        [MemberData(nameof(InvalidPolygons))]
        public void Invalid_Polygon_Should_Be_Rejected(PolygonMeasurementData polygon) => Assert.Throws<ArgumentException>(() => polygon.CreateValidatedCopy());

        public static TheoryData<PolygonMeasurementData> InvalidPolygons => new()
        {
            new PolygonMeasurementData { Points = null! },
            Create((0, 0), (1, 0)),
            Create((0, 0), (1, 0), (0, 0)),
            Create((0, 0), (1, 0), (0, 1), (0, 0)),
            Create((0, 0), (1, 0), (2, 0)),
            Create((0, 0), (2, 2), (0, 2), (2, 0)),
            Create((0, 0), (double.NaN, 1), (1, 0))
        };

        private static PolygonMeasurementData Create(params (double X, double Y)[] points)
        {
            var result = new PolygonMeasurementData { Points = new List<Point2D>() };
            foreach ((double x, double y) in points) result.Points.Add(new Point2D { X = x, Y = y });
            return result;
        }
    }
}
