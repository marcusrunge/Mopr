using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contexts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Implementations;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Models.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Test
{
    public sealed class EllipseMeasurementPersistenceTests
    {
        [Fact]
        public void EllipseMeasurementData_Should_RoundTrip_Through_Existing_Serializer()
        {
            var source = CreateEllipse(3, 4, 5, 6, 270);
            string json = MeasurementDataSerializer.Serialize(source);
            MeasurementData loadedData = MeasurementDataSerializer.Deserialize(MeasurementType.Ellipse, json) ?? throw new InvalidDataException("Ellipse measurement data did not deserialize.");
            EllipseMeasurementData loaded = Assert.IsType<EllipseMeasurementData>(loadedData);

            Assert.Equal(MeasurementType.Ellipse, MeasurementDataSerializer.GetMeasurementType(loaded));
            Assert.Equal(source.Version, loaded.Version);
            Assert.Equal(source.Center.X, loaded.Center.X);
            Assert.Equal(source.Center.Y, loaded.Center.Y);
            Assert.Equal(source.Width, loaded.Width);
            Assert.Equal(source.Height, loaded.Height);
            Assert.Equal(90, loaded.RotationDegrees);
        }

        [Fact]
        public void Legacy_Ellipse_Json_Without_Version_Should_Deserialize_With_Default_Version()
        {
            const string legacyJson = "{\"Center\":{\"X\":3,\"Y\":4},\"Width\":5,\"Height\":6,\"RotationDegrees\":-45}";

            EllipseMeasurementData loaded = Assert.IsType<EllipseMeasurementData>(MeasurementDataSerializer.Deserialize(MeasurementType.Ellipse, legacyJson));

            Assert.Equal(1, loaded.Version);
            Assert.Equal(3, loaded.Center.X);
            Assert.Equal(4, loaded.Center.Y);
            Assert.Equal(5, loaded.Width);
            Assert.Equal(6, loaded.Height);
            Assert.Equal(135, loaded.RotationDegrees);
        }

        [Fact]
        public void EllipseSerializer_Should_Reject_Invalid_Geometry()
        {
            Assert.Throws<ArgumentException>(() => MeasurementDataSerializer.Serialize(CreateEllipse(1, 2, 0, 4, 0)));
            Assert.Throws<ArgumentException>(() => MeasurementDataSerializer.Deserialize(MeasurementType.Ellipse, "{\"Center\":{\"X\":1,\"Y\":2},\"Width\":3,\"Height\":0,\"RotationDegrees\":0}"));
        }

        private static EllipseMeasurementData CreateEllipse(double centerX, double centerY, double width, double height, double rotationDegrees) => new()
        {
            Center = new Point2D { X = centerX, Y = centerY },
            Width = width,
            Height = height,
            RotationDegrees = rotationDegrees
        };
    }

    public sealed class EllipseImagingSessionPersistenceTests
    {
        [Fact]
        public async Task EllipseMeasurement_Should_Create_Update_Load_And_Delete_Through_Existing_Persistence_Path()
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            TestPersistenceContext context = await TestPersistenceContext.CreateAsync(cancellationToken);
            Guid entityId = Guid.NewGuid();
            EllipseMeasurementData originalData = CreateEllipse(10, 20, 30, 40, -45);
            var createChange = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Created, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Ellipse, originalData, "Ellipse title", "Ellipse description", 12);

            ImagingSessionPersistenceSaveResult createResult = await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [createChange]), cancellationToken);
            Assert.Equal(entityId, Assert.Single(createResult.PersistedMeasurementEntityIds));

            PersistedImagingMeasurement created = Assert.Single(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
            EllipseMeasurementData createdData = Assert.IsType<EllipseMeasurementData>(created.Data);
            Assert.Equal(entityId, created.EntityId);
            Assert.Equal(TestPersistenceContext.StudyInstanceUid, created.StudyInstanceUid);
            Assert.Equal(TestPersistenceContext.SeriesInstanceUid, created.SeriesInstanceUid);
            Assert.Equal(TestPersistenceContext.SopInstanceUid, created.SopInstanceUid);
            Assert.Equal(12, created.FrameIndex);
            Assert.Equal(MeasurementType.Ellipse, created.MeasurementType);
            Assert.Equal(10, createdData.Center.X);
            Assert.Equal(20, createdData.Center.Y);
            Assert.Equal(30, createdData.Width);
            Assert.Equal(40, createdData.Height);
            Assert.Equal(135, createdData.RotationDegrees);
            Assert.Equal("Ellipse title", created.Title);
            Assert.Equal("Ellipse description", created.Description);
            IList<Measurement> createdRows = await context.MeasurementRepository.GetByInstanceIdAsync(context.InstanceId, cancellationToken);
            Measurement createdEntity = Assert.Single(createdRows, measurement => measurement.EntityId == entityId);

            var updatedData = CreateEllipse(15, 25, 35, 45, 225);
            var updateChange = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Modified, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Ellipse, updatedData, "Updated ellipse", "Updated description", 12);
            ImagingSessionPersistenceSaveResult updateResult = await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [updateChange]), cancellationToken);
            Assert.Equal(entityId, Assert.Single(updateResult.PersistedMeasurementEntityIds));

            IList<Measurement> repositoryRows = await context.MeasurementRepository.GetByInstanceIdAsync(context.InstanceId, cancellationToken);
            Measurement entity = Assert.Single(repositoryRows, measurement => measurement.EntityId == entityId);
            Measurement reloadedEntity = await context.MeasurementRepository.GetByIdAsync(entity.Id, cancellationToken) ?? throw new InvalidOperationException("The updated Ellipse entity was not found.");
            Assert.Equal(createdEntity.Id, entity.Id);
            Assert.Equal(createdEntity.Id, reloadedEntity.Id);
            Assert.Equal(entityId, reloadedEntity.EntityId);
            Assert.Equal(MeasurementType.Ellipse, reloadedEntity.MeasurementType);
            Assert.Equal(12, reloadedEntity.FrameIndex);

            PersistedImagingMeasurement updated = Assert.Single(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
            EllipseMeasurementData loadedData = Assert.IsType<EllipseMeasurementData>(updated.Data);
            Assert.Equal(15, loadedData.Center.X);
            Assert.Equal(25, loadedData.Center.Y);
            Assert.Equal(35, loadedData.Width);
            Assert.Equal(45, loadedData.Height);
            Assert.Equal(45, loadedData.RotationDegrees);
            Assert.Equal("Updated ellipse", updated.Title);
            Assert.Equal("Updated description", updated.Description);

            var deleteChange = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Deleted, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Ellipse, null, null, null, 12);
            ImagingSessionPersistenceSaveResult deleteResult = await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [deleteChange]), cancellationToken);
            Assert.Equal(entityId, Assert.Single(deleteResult.PersistedMeasurementEntityIds));
            Assert.Null(await context.MeasurementRepository.GetByIdAsync(entity.Id, cancellationToken));
            Assert.DoesNotContain(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
        }

        private static EllipseMeasurementData CreateEllipse(double centerX, double centerY, double width, double height, double rotationDegrees) => new()
        {
            Center = new Point2D { X = centerX, Y = centerY },
            Width = width,
            Height = height,
            RotationDegrees = rotationDegrees
        };

        private sealed class TestPersistenceContext
        {
            internal const string StudyInstanceUid = "ellipse-study";
            internal const string SeriesInstanceUid = "ellipse-series";
            internal const string SopInstanceUid = "ellipse-instance";
            internal const int UserId = 1;

            private TestPersistenceContext(IImagingSessionPersistenceService imagingSession, IMeasurementRepository measurementRepository, int instanceId)
            {
                ImagingSession = imagingSession;
                MeasurementRepository = measurementRepository;
                InstanceId = instanceId;
            }

            internal IImagingSessionPersistenceService ImagingSession { get; }
            internal int InstanceId { get; }
            internal IMeasurementRepository MeasurementRepository { get; }

            internal static async Task<TestPersistenceContext> CreateAsync(CancellationToken cancellationToken)
            {
                var options = new DbContextOptionsBuilder<PersistenceDbContext>()
                    .UseInMemoryDatabase($"ellipse-session-{Guid.NewGuid():N}")
                    .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                    .Options;
                int instanceId;
                await using (var seedContext = new PersistenceDbContext(options))
                {
                    var user = new User { Id = UserId, LoginName = "EllipsePersistenceTest", IsActive = true };
                    seedContext.Users.Add(user);
                    await seedContext.SaveChangesAsync(cancellationToken);
                    var repositoryLocation = new RepositoryLocation { Name = "Ellipse test", RootPath = Path.GetTempPath(), IsEnabled = true, IsDefault = true, CreatedByUserId = UserId };
                    seedContext.RepositoryLocations.Add(repositoryLocation);
                    var study = new Study { StudyInstanceUid = StudyInstanceUid, CreatedByUserId = UserId };
                    seedContext.Studies.Add(study);
                    await seedContext.SaveChangesAsync(cancellationToken);
                    var series = new Series { StudyId = study.Id, SeriesInstanceUid = SeriesInstanceUid, CreatedByUserId = UserId };
                    seedContext.Series.Add(series);
                    await seedContext.SaveChangesAsync(cancellationToken);
                    var instance = new Instance { SeriesId = series.Id, RepositoryLocationId = repositoryLocation.Id, SopInstanceUid = SopInstanceUid, CreatedByUserId = UserId };
                    seedContext.Instances.Add(instance);
                    await seedContext.SaveChangesAsync(cancellationToken);
                    instanceId = instance.Id;
                }

                var persistenceBase = new Mock<IPersistenceBase>(MockBehavior.Strict);
                persistenceBase.Setup(baseService => baseService.CreateDbContext()).Returns(() => new PersistenceDbContext(options));
                persistenceBase
                    .Setup(value => value.ExecuteAsync("ImagingSession.Save", It.IsAny<Func<CancellationToken, Task<ImagingSessionPersistenceSaveResult>>>(), It.IsAny<CancellationToken>()))
                    .Returns((string _, Func<CancellationToken, Task<ImagingSessionPersistenceSaveResult>> action, CancellationToken operationCancellationToken) => action(operationCancellationToken));
                IImagingSessionPersistenceService imagingSession = ImagingSessionPersistenceService.Create(persistenceBase.Object, CreationLifetime.Scoped) ?? throw new InvalidOperationException("The imaging-session persistence service could not be created.");
                IMeasurementRepository measurementRepository = Implementations.MeasurementRepository.Create(persistenceBase.Object, CreationLifetime.Scoped) ?? throw new InvalidOperationException("The measurement repository could not be created.");
                return new TestPersistenceContext(imagingSession, measurementRepository, instanceId);
            }
        }
    }
}