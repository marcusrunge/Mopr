using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using System;
using System.Collections.Generic;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class FreehandMeasurementDataTests
    {
        [Fact]
        public void Valid_Freehand_Contour_Should_Create_Defensive_Copy_And_Remove_Closing_Duplicate()
        {
            FreehandMeasurementData source = Create((0, 0), (4, 0), (4, 4), (0, 4), (0, 0));
            FreehandMeasurementData copy = source.CreateValidatedCopy();
            source.Points[0].X = 99;
            Assert.Equal(0, copy.Points[0].X);
            Assert.Equal(4, copy.Points.Count);
        }

        [Theory]
        [MemberData(nameof(InvalidContours))]
        public void Invalid_Freehand_Contour_Should_Be_Rejected(FreehandMeasurementData contour) => Assert.Throws<ArgumentException>(() => contour.CreateValidatedCopy());

        public static TheoryData<FreehandMeasurementData> InvalidContours => new()
        {
            new FreehandMeasurementData { Points = null! },
            Create((0, 0), (1, 0)),
            Create((0, 0), (1, 0), (2, 0)),
            Create((0, 0), (double.NaN, 1), (1, 0))
        };

        private static FreehandMeasurementData Create(params (double X, double Y)[] points)
        {
            var result = new FreehandMeasurementData { Points = new List<Point2D>() };
            foreach ((double x, double y) in points) result.Points.Add(new Point2D { X = x, Y = y });
            return result;
        }
    }
}
