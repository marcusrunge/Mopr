using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using System;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class RoiDiameterCalculatorTests
    {
        [Fact]
        public void Rectangle_Should_Calculate_Feret_And_Equivalent_Circular_Diameters()
        {
            Point2D[] contour = [new() { X = 0, Y = 0 }, new() { X = 4, Y = 0 }, new() { X = 4, Y = 2 }, new() { X = 0, Y = 2 }];
            RoiDiameterStatistics result = RoiDiameterCalculator.Calculate(contour, 8, null, null);
            Assert.Equal(2, result.MinimumFeret, 2);
            Assert.Equal(Math.Sqrt(20), result.MaximumFeret, 2);
            Assert.Equal(12 / Math.PI, result.MeanFeret, 3);
            Assert.Equal(2 * Math.Sqrt(8 / Math.PI), result.EquivalentCircular, 10);
            Assert.Equal(RoiDiameterUnit.Pixels, result.Unit);
        }

        [Fact]
        public void Pixel_Spacing_Should_Produce_Millimeter_Diameters()
        {
            Point2D[] contour = [new() { X = 0, Y = 0 }, new() { X = 4, Y = 0 }, new() { X = 4, Y = 2 }, new() { X = 0, Y = 2 }];
            RoiDiameterStatistics result = RoiDiameterCalculator.Calculate(contour, 8, 0.5, 2);
            Assert.Equal(RoiDiameterUnit.Millimeters, result.Unit);
            Assert.Equal(2, result.MinimumFeret, 2);
            Assert.Equal(Math.Sqrt(20), result.MaximumFeret, 2);
            Assert.Equal(2 * Math.Sqrt(8 / Math.PI), result.EquivalentCircular, 10);
        }
    }
}
