using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Models.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Serialization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Test
{
    public sealed class AngleMeasurementPersistenceTests
    {
        [Fact]
        public void AngleMeasurementData_Should_RoundTrip_Through_Existing_Serializer()
        {
            var source = CreateAngleData();
            string json = MeasurementDataSerializer.Serialize(source);
            MeasurementData loadedData = MeasurementDataSerializer.Deserialize(MeasurementType.Angle, json) ?? throw new InvalidDataException("Angle measurement data did not deserialize.");
            AngleMeasurementData loaded = Assert.IsType<AngleMeasurementData>(loadedData);

            Assert.Equal(MeasurementType.Angle, MeasurementDataSerializer.GetMeasurementType(loaded));
            Assert.Equal(source.Point1.X, loaded.Point1.X);
            Assert.Equal(source.Point1.Y, loaded.Point1.Y);
            Assert.Equal(source.Vertex.X, loaded.Vertex.X);
            Assert.Equal(source.Vertex.Y, loaded.Vertex.Y);
            Assert.Equal(source.Point2.X, loaded.Point2.X);
            Assert.Equal(source.Point2.Y, loaded.Point2.Y);
            Assert.Equal(source.AngleMode, loaded.AngleMode);
        }

        [Fact]
        public void Existing_Angle_Json_Without_AngleMode_Should_Default_To_Inner()
        {
            const string legacyJson = "{\"Vertex\":{\"X\":3,\"Y\":4},\"Point1\":{\"X\":1,\"Y\":2},\"Point2\":{\"X\":5,\"Y\":6}}";

            var loaded = Assert.IsType<AngleMeasurementData>(MeasurementDataSerializer.Deserialize(MeasurementType.Angle, legacyJson));

            Assert.Equal(AngleMeasurementMode.Inner, loaded.AngleMode);
        }

        private static AngleMeasurementData CreateAngleData() => new()
        {
            Point1 = new Point2D { X = 1, Y = 2 },
            Vertex = new Point2D { X = 3, Y = 4 },
            Point2 = new Point2D { X = 5, Y = 6 },
            AngleMode = AngleMeasurementMode.Reflex
        };
    }
}
