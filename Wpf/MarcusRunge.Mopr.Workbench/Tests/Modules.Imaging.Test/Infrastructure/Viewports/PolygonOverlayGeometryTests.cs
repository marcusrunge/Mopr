using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using System;
using System.Collections.Generic;
using System.Windows;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class PolygonOverlayGeometryTests
    {
        [Fact]
        public void Rectangle_Should_Calculate_Area_Perimeter_And_Bounds()
        {
            PolygonOverlayGeometry geometry = Create((1, 2), (5, 2), (5, 5), (1, 5));
            Assert.Equal(12, geometry.Area, 10);
            Assert.Equal(14, geometry.Perimeter, 10);
            Assert.Equal(new PolygonBounds(1, 2, 5, 5), geometry.Bounds);
        }

        [Fact]
        public void Triangle_Should_Calculate_Area_Independent_Of_Winding()
        {
            Assert.Equal(6, Create((0, 0), (4, 0), (0, 3)).Area, 10);
            Assert.Equal(6, Create((0, 3), (4, 0), (0, 0)).Area, 10);
        }

        [Fact]
        public void Concave_Polygon_Should_Use_Even_Odd_Containment()
        {
            PolygonOverlayGeometry geometry = Create((0, 0), (4, 0), (4, 4), (2, 2), (0, 4));
            Assert.True(geometry.ContainsImagePoint(new Point(1, 1)));
            Assert.True(geometry.ContainsImagePoint(new Point(2, 2)));
            Assert.False(geometry.ContainsImagePoint(new Point(2, 3)));
        }

        [Fact]
        public void Contour_And_Vertex_Hit_Test_Should_Respect_Tolerance()
        {
            PolygonOverlayGeometry geometry = Create((0, 0), (4, 0), (0, 3));
            Assert.True(geometry.IsNearContour(new Point(2, 0.2), 0.25));
            Assert.False(geometry.IsNearContour(new Point(2, 0.3), 0.25));
            Assert.Equal(0, geometry.FindVertex(new Point(0.1, 0.1), 0.2));
            Assert.Equal(-1, geometry.FindVertex(new Point(0.3, 0.3), 0.2));
        }

        [Fact]
        public void Move_And_Vertex_Move_Should_Return_New_Validated_Geometries()
        {
            PolygonOverlayGeometry source = Create((0, 0), (4, 0), (0, 3));
            PolygonOverlayGeometry moved = source.Move(2, 5);
            PolygonOverlayGeometry edited = source.MoveVertex(1, new Point(5, 0));
            Assert.Equal(new Point(2, 5), moved.Points[0]);
            Assert.Equal(new Point(0, 0), source.Points[0]);
            Assert.Equal(7.5, edited.Area, 10);
        }

        [Fact]
        public void Vertex_Move_Creating_Self_Intersection_Should_Be_Rejected()
        {
            PolygonOverlayGeometry source = Create((0, 0), (4, 0), (4, 4), (0, 4));
            Assert.Throws<ArgumentException>(() => source.MoveVertex(1, new Point(-1, 3)));
        }

        private static PolygonOverlayGeometry Create(params (double X, double Y)[] points)
        {
            var data = new PolygonMeasurementData { Points = new List<Point2D>() };
            foreach ((double x, double y) in points) data.Points.Add(new Point2D { X = x, Y = y });
            return PolygonOverlayGeometry.FromData(data);
        }
    }
}
