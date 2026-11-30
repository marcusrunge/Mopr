using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Infrastructure.Viewports
{
    public sealed class EllipseMeasurementDataTests
    {
        [Fact]
        public void CreateValidatedCopy_Should_Create_Independent_Canonical_Copy()
        {
            EllipseMeasurementData source = new()
            {
                Version = 3,
                Center = new Point2D { X = 10.5, Y = 20.25 },
                Width = 12,
                Height = 8,
                RotationDegrees = 225
            };

            EllipseMeasurementData result = source.CreateValidatedCopy();

            Assert.NotSame(source, result);
            Assert.NotSame(source.Center, result.Center);
            Assert.Equal(3, result.Version);
            Assert.Equal(10.5, result.Center.X);
            Assert.Equal(20.25, result.Center.Y);
            Assert.Equal(12, result.Width);
            Assert.Equal(8, result.Height);
            Assert.Equal(45, result.RotationDegrees);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(45, 45)]
        [InlineData(179, 179)]
        [InlineData(180, 0)]
        [InlineData(181, 1)]
        [InlineData(360, 0)]
        [InlineData(540, 0)]
        [InlineData(-1, 179)]
        [InlineData(-90, 90)]
        [InlineData(-180, 0)]
        [InlineData(-181, 179)]
        public void NormalizeRotationDegrees_Should_Return_Canonical_Half_Turn_Rotation(double rotationDegrees, double expected)
        {
            double result = EllipseMeasurementData.NormalizeRotationDegrees(rotationDegrees);

            Assert.Equal(expected, result, 10);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void NormalizeRotationDegrees_Should_Reject_NonFinite_Rotation(double rotationDegrees)
        {
            ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => EllipseMeasurementData.NormalizeRotationDegrees(rotationDegrees));

            Assert.Equal(nameof(rotationDegrees), exception.ParamName);
        }

        [Fact]
        public void CreateValidatedCopy_Should_Reject_Null_Center()
        {
            EllipseMeasurementData source = CreateValidData();
            source.Center = null!;

            ArgumentException exception = Assert.Throws<ArgumentException>(() => source.CreateValidatedCopy());

            Assert.Contains("Ellipse center", exception.Message, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData(double.NaN, 20)]
        [InlineData(double.PositiveInfinity, 20)]
        [InlineData(double.NegativeInfinity, 20)]
        [InlineData(10, double.NaN)]
        [InlineData(10, double.PositiveInfinity)]
        [InlineData(10, double.NegativeInfinity)]
        public void CreateValidatedCopy_Should_Reject_NonFinite_Center(double x, double y)
        {
            EllipseMeasurementData source = CreateValidData();
            source.Center = new Point2D { X = x, Y = y };

            ArgumentException exception = Assert.Throws<ArgumentException>(() => source.CreateValidatedCopy());

            Assert.Contains("Ellipse center", exception.Message, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void CreateValidatedCopy_Should_Reject_Invalid_Width(double width)
        {
            EllipseMeasurementData source = CreateValidData();
            source.Width = width;

            ArgumentException exception = Assert.Throws<ArgumentException>(() => source.CreateValidatedCopy());

            Assert.Contains("Ellipse width", exception.Message, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void CreateValidatedCopy_Should_Reject_Invalid_Height(double height)
        {
            EllipseMeasurementData source = CreateValidData();
            source.Height = height;

            ArgumentException exception = Assert.Throws<ArgumentException>(() => source.CreateValidatedCopy());

            Assert.Contains("Ellipse height", exception.Message, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void CreateValidatedCopy_Should_Reject_NonFinite_Rotation(double rotationDegrees)
        {
            EllipseMeasurementData source = CreateValidData();
            source.RotationDegrees = rotationDegrees;

            ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => source.CreateValidatedCopy());

            Assert.Equal(nameof(rotationDegrees), exception.ParamName);
            Assert.Contains("Ellipse rotation", exception.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void CreateValidatedCopy_Should_Not_Change_Source_Data()
        {
            EllipseMeasurementData source = new()
            {
                Version = 2,
                Center = new Point2D { X = 4, Y = 6 },
                Width = 10,
                Height = 5,
                RotationDegrees = -30
            };

            EllipseMeasurementData result = source.CreateValidatedCopy();

            Assert.Equal(-30, source.RotationDegrees);
            Assert.Equal(150, result.RotationDegrees);

            result.Center.X = 100;
            result.Width = 200;

            Assert.Equal(4, source.Center.X);
            Assert.Equal(10, source.Width);
        }

        private static EllipseMeasurementData CreateValidData() => new()
        {
            Version = 1,
            Center = new Point2D { X = 10, Y = 20 },
            Width = 12,
            Height = 8,
            RotationDegrees = 30
        };
    }
}