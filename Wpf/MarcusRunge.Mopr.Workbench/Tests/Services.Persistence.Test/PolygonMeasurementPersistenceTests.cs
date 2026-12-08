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

using System.Linq;
namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Test
{
    public sealed class PolygonImagingSessionPersistenceTests
    {
        [Fact]
        public async Task PolygonMeasurement_Should_Create_Update_Load_And_Delete_Through_Existing_Persistence_Path()
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            TestPersistenceContext context = await TestPersistenceContext.CreateAsync(cancellationToken);
            Guid entityId = Guid.NewGuid();
            PolygonMeasurementData originalData = CreatePolygon((10, 20), (40, 20), (45, 50), (25, 65), (5, 45));
            var createChange = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Created, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Polygon, originalData, "Polygon title", "Polygon description", 12);

            ImagingSessionPersistenceSaveResult createResult = await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [createChange]), cancellationToken);
            Assert.Equal(entityId, Assert.Single(createResult.PersistedMeasurementEntityIds));

            PersistedImagingMeasurement created = Assert.Single(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
            PolygonMeasurementData createdData = Assert.IsType<PolygonMeasurementData>(created.Data);
            Assert.Equal(entityId, created.EntityId);
            Assert.Equal(TestPersistenceContext.StudyInstanceUid, created.StudyInstanceUid);
            Assert.Equal(TestPersistenceContext.SeriesInstanceUid, created.SeriesInstanceUid);
            Assert.Equal(TestPersistenceContext.SopInstanceUid, created.SopInstanceUid);
            Assert.Equal(12, created.FrameIndex);
            Assert.Equal(MeasurementType.Polygon, created.MeasurementType);
            Assert.Equal(originalData.Points.Count, createdData.Points.Count);
            Assert.All(originalData.Points.Zip(createdData.Points), pair => { Assert.Equal(pair.First.X, pair.Second.X); Assert.Equal(pair.First.Y, pair.Second.Y); });
            Assert.Equal("Polygon title", created.Title);
            Assert.Equal("Polygon description", created.Description);
            IList<Measurement> createdRows = await context.MeasurementRepository.GetByInstanceIdAsync(context.InstanceId, cancellationToken);
            Measurement createdEntity = Assert.Single(createdRows, measurement => measurement.EntityId == entityId);

            PolygonMeasurementData updatedData = CreatePolygon((15, 25), (50, 25), (55, 60), (30, 75), (5, 58));
            var updateChange = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Modified, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Polygon, updatedData, "Updated polygon", "Updated description", 12);
            ImagingSessionPersistenceSaveResult updateResult = await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [updateChange]), cancellationToken);
            Assert.Equal(entityId, Assert.Single(updateResult.PersistedMeasurementEntityIds));

            IList<Measurement> repositoryRows = await context.MeasurementRepository.GetByInstanceIdAsync(context.InstanceId, cancellationToken);
            Measurement entity = Assert.Single(repositoryRows, measurement => measurement.EntityId == entityId);
            Measurement reloadedEntity = await context.MeasurementRepository.GetByIdAsync(entity.Id, cancellationToken) ?? throw new InvalidOperationException("The updated Ellipse entity was not found.");
            Assert.Equal(createdEntity.Id, entity.Id);
            Assert.Equal(createdEntity.Id, reloadedEntity.Id);
            Assert.Equal(entityId, reloadedEntity.EntityId);
            Assert.Equal(MeasurementType.Polygon, reloadedEntity.MeasurementType);
            Assert.Equal(12, reloadedEntity.FrameIndex);

            PersistedImagingMeasurement updated = Assert.Single(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
            PolygonMeasurementData loadedData = Assert.IsType<PolygonMeasurementData>(updated.Data);
            Assert.Equal(updatedData.Points.Count, loadedData.Points.Count);
            Assert.All(updatedData.Points.Zip(loadedData.Points), pair => { Assert.Equal(pair.First.X, pair.Second.X); Assert.Equal(pair.First.Y, pair.Second.Y); });
            Assert.Equal("Updated polygon", updated.Title);
            Assert.Equal("Updated description", updated.Description);

            var deleteChange = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Deleted, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Polygon, null, null, null, 12);
            ImagingSessionPersistenceSaveResult deleteResult = await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [deleteChange]), cancellationToken);
            Assert.Equal(entityId, Assert.Single(deleteResult.PersistedMeasurementEntityIds));
            Assert.Null(await context.MeasurementRepository.GetByIdAsync(entity.Id, cancellationToken));
            Assert.DoesNotContain(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
        }

        private static PolygonMeasurementData CreatePolygon(params (double X, double Y)[] points) => new() { Points = [.. points.Select(point => new Point2D { X = point.X, Y = point.Y })] };

        private sealed class TestPersistenceContext
        {
            internal const string StudyInstanceUid = "polygon-study";
            internal const string SeriesInstanceUid = "polygon-series";
            internal const string SopInstanceUid = "polygon-instance";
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
                    var repositoryLocation = new RepositoryLocation { Name = "Polygon test", RootPath = Path.GetTempPath(), IsEnabled = true, IsDefault = true, CreatedByUserId = UserId };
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
