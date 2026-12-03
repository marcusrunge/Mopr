using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class FreehandPointReducerTests
    {
        [Fact]
        public void Long_Straight_Sections_Should_Be_Reduced_Without_Losing_Closure_Shape()
        {
            List<Point2D> points = [.. Enumerable.Range(0, 501).Select(index => new Point2D { X = index / 10.0, Y = 0 }), new() { X = 50, Y = 20 }, new() { X = 0, Y = 20 }];
            IReadOnlyList<Point2D> result = FreehandPointReducer.Reduce(points);
            Assert.InRange(result.Count, 3, 10);
            Assert.Equal(0, result[0].X);
        }

        [Fact]
        public void Thousand_Point_Curve_Should_Be_Reduced_And_Remain_Finite()
        {
            List<Point2D> points = [.. Enumerable.Range(0, 1200).Select(index => new Point2D { X = index / 20.0, Y = 20 + 10 * System.Math.Sin(index / 80.0) }), new() { X = 59.95, Y = 50 }, new() { X = 0, Y = 50 }];
            IReadOnlyList<Point2D> result = FreehandPointReducer.Reduce(points);
            Assert.InRange(result.Count, 3, 250);
            Assert.All(result, point => Assert.True(double.IsFinite(point.X) && double.IsFinite(point.Y)));
        }

        [Fact]
        public void Consecutive_Close_Points_Should_Be_Sampled_By_Image_Pixel_Distance()
        {
            Point2D[] points = [new() { X = 0, Y = 0 }, new() { X = 0.25, Y = 0.25 }, new() { X = 2, Y = 0 }, new() { X = 2, Y = 2 }, new() { X = 0, Y = 2 }];
            IReadOnlyList<Point2D> result = FreehandPointReducer.Reduce(points, minimumDistance: 1.5, tolerance: 0);
            Assert.DoesNotContain(result, point => point.X == 0.25 && point.Y == 0.25);
            Assert.Equal(4, result.Count);
        }
    }
}
