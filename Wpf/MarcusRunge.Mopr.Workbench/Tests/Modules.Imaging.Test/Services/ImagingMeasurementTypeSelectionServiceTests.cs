using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Services
{
    public sealed class ImagingMeasurementTypeSelectionServiceTests
    {
        [Theory]
        [InlineData(MeasurementType.Length)]
        [InlineData(MeasurementType.Angle)]
        [InlineData(MeasurementType.Ellipse)]
        [InlineData(MeasurementType.Rectangle)]
        [InlineData(MeasurementType.Polygon)]
        [InlineData(MeasurementType.Freehand)]
        [InlineData(MeasurementType.Annotation)]
        public void SetActiveMeasurementType_Should_Accept_Available_Measurement_Types(MeasurementType measurementType)
        {
            var service = new ImagingMeasurementTypeSelectionService();
            int changeCount = 0;
            service.ActiveMeasurementTypeChanged += (_, _) => changeCount++;

            service.SetActiveMeasurementType(measurementType);

            Assert.Equal(measurementType, service.ActiveMeasurementType);
            Assert.Equal(measurementType == MeasurementType.Length ? 0 : 1, changeCount);
        }

        [Theory]
        [InlineData(MeasurementType.Unknown)]
        [InlineData(MeasurementType.Point)]
        [InlineData(MeasurementType.Area)]
        public void SetActiveMeasurementType_Should_Reject_Unavailable_Measurement_Types(MeasurementType measurementType)
        {
            var service = new ImagingMeasurementTypeSelectionService();

            Assert.Throws<ArgumentOutOfRangeException>(() => service.SetActiveMeasurementType(measurementType));
            Assert.Equal(MeasurementType.Length, service.ActiveMeasurementType);
        }

        [Fact]
        public void SetActiveMeasurementType_Should_Not_Raise_Event_For_Current_Type()
        {
            var service = new ImagingMeasurementTypeSelectionService();
            int changeCount = 0;
            service.ActiveMeasurementTypeChanged += (_, _) => changeCount++;

            service.SetActiveMeasurementType(MeasurementType.Ellipse);
            service.SetActiveMeasurementType(MeasurementType.Ellipse);

            Assert.Equal(1, changeCount);
        }
    }
}