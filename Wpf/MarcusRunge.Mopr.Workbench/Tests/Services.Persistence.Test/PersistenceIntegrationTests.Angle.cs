using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Serialization;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Test
{
    public sealed partial class PersistenceIntegrationTests
    {
        [Fact, Priority(37)]
        public async Task AngleMeasurement_Should_Save_And_Reload_With_Identity_And_Frame()
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            AngleMeasurementData data = new()
            {
                Point1 = new Point2D { X = 1, Y = 2 },
                Vertex = new Point2D { X = 3, Y = 4 },
                Point2 = new Point2D { X = 5, Y = 6 },
                AngleMode = AngleMeasurementMode.Reflex
            };
            Measurement measurement = new()
            {
                InstanceId = _fixture.InstanceId,
                CreatedByUserId = _fixture.UserId,
                EntityId = Guid.NewGuid(),
                MeasurementType = MeasurementType.Angle,
                DataJson = MeasurementDataSerializer.Serialize(data),
                Title = "Angle title",
                Description = "Angle description",
                FrameIndex = 12
            };

            try
            {
                await _fixture.Persistence!.Measurement!.AddAsync(measurement, cancellationToken);
                Measurement loaded = await _fixture.Persistence.Measurement.GetByIdAsync(measurement.Id, cancellationToken) ?? throw new InvalidOperationException("The persisted angle measurement was not found.");
                AngleMeasurementData loadedData = Assert.IsType<AngleMeasurementData>(MeasurementDataSerializer.Deserialize(loaded.MeasurementType, loaded.DataJson!));

                Assert.Equal(MeasurementType.Angle, loaded.MeasurementType);
                Assert.Equal(measurement.EntityId, loaded.EntityId);
                Assert.Equal("Angle title", loaded.Title);
                Assert.Equal("Angle description", loaded.Description);
                Assert.Equal(12, loaded.FrameIndex);
                Assert.Equal(data.Point1.X, loadedData.Point1.X);
                Assert.Equal(data.Vertex.Y, loadedData.Vertex.Y);
                Assert.Equal(data.Point2.X, loadedData.Point2.X);
                Assert.Equal(AngleMeasurementMode.Reflex, loadedData.AngleMode);
            }
            finally
            {
                if (measurement.Id > 0) await _fixture.Persistence!.Measurement!.DeleteAsync(measurement, cancellationToken);
            }
        }
    }
}
