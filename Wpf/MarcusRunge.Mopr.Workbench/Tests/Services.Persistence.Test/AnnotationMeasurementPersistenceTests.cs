using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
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
    public sealed class AnnotationImagingSessionPersistenceTests
    {
        [Fact]
        public async Task Saved_Annotation_Should_Retain_Entity_Identity_And_Not_Duplicate_On_Repeated_Update()
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            TestPersistenceContext context = await TestPersistenceContext.CreateAsync(cancellationToken);
            Guid entityId = Guid.NewGuid();
            var data = new AnnotationMeasurementData { Location = new Point2D { X = 10, Y = 20 }, Text = "Review candidate" };
            var created = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Created, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Annotation, data, "Finding", null, 12);
            var modified = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Modified, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Annotation, data, "Finding", null, 12);

            await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [created]), cancellationToken);
            await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [modified]), cancellationToken);
            await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [modified]), cancellationToken);

            PersistedImagingMeasurement reloaded = Assert.Single(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
            Assert.Equal(entityId, reloaded.EntityId);
            Assert.Equal(12, reloaded.FrameIndex);
            Assert.Equal("Review candidate", Assert.IsType<AnnotationMeasurementData>(reloaded.Data).Text);
            Measurement entity = Assert.IsType<Measurement>(await context.MeasurementRepository.GetByEntityIdAsync(entityId, cancellationToken));
            Assert.Equal(entityId, entity.EntityId);
        }

        [Fact]
        public async Task Persisted_Annotation_And_Review_Should_Reload_With_Identical_Subject_Identity()
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            TestPersistenceContext context = await TestPersistenceContext.CreateAsync(cancellationToken);
            Guid entityId = Guid.NewGuid();
            var data = new AnnotationMeasurementData { Location = new Point2D { X = 10, Y = 20 }, Text = "Review candidate" };
            var change = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Created, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Annotation, data, "Finding", null, 12);
            await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [change]), cancellationToken);

            Measurement measurement = Assert.IsType<Measurement>(await context.MeasurementRepository.GetByEntityIdAsync(entityId, cancellationToken));
            Guid threadId = Guid.NewGuid();
            DateTime now = DateTime.UtcNow;
            var subject = new ReviewSubjectReference { SubjectType = ReviewSubjectType.Measurement, SubjectEntityId = measurement.EntityId, StudyInstanceUid = TestPersistenceContext.StudyInstanceUid, SeriesInstanceUid = TestPersistenceContext.SeriesInstanceUid, SopInstanceUid = TestPersistenceContext.SopInstanceUid, FrameIndex = 12 };
            var thread = new ReviewThread { Id = threadId, Subject = subject, SubjectDisplayTextSnapshot = "Finding", State = ReviewState.Open, Priority = ReviewPriority.Normal, CreatedByUserId = TestPersistenceContext.UserId, CreatedAtUtc = now, Version = 1, Comments = [new ReviewComment { Id = Guid.NewGuid(), ThreadId = threadId, AuthorUserId = TestPersistenceContext.UserId, CreatedAtUtc = now, Text = "Please verify" }] };
            await context.ReviewRepository.AddAsync(thread, cancellationToken);

            ReviewThread reloaded = Assert.IsType<ReviewThread>(await context.ReviewRepository.GetAsync(threadId, cancellationToken));
            Measurement reloadedMeasurement = Assert.IsType<Measurement>(await context.MeasurementRepository.GetByEntityIdAsync(reloaded.Subject.SubjectEntityId, cancellationToken));
            Assert.Equal(entityId, reloadedMeasurement.EntityId);
            Assert.Equal(entityId, reloaded.Subject.SubjectEntityId);
            Assert.Equal(subject.StudyInstanceUid, reloaded.Subject.StudyInstanceUid);
            Assert.Equal(subject.SeriesInstanceUid, reloaded.Subject.SeriesInstanceUid);
            Assert.Equal(subject.SopInstanceUid, reloaded.Subject.SopInstanceUid);
            Assert.Equal(subject.FrameIndex, reloaded.Subject.FrameIndex);
            Assert.Equal("Please verify", Assert.Single(reloaded.Comments).Text);
        }

        [Fact]
        public async Task AnnotationMeasurement_Should_Create_Update_Load_And_Delete_Through_Existing_Persistence_Path()
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            TestPersistenceContext context = await TestPersistenceContext.CreateAsync(cancellationToken);
            Guid entityId = Guid.NewGuid();
            var originalData = new AnnotationMeasurementData { Location = new Point2D { X = 10, Y = 20 }, Text = "First line\nSecond line" };
            var createChange = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Created, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Annotation, originalData, "Annotation title", "Annotation description", 12);

            ImagingSessionPersistenceSaveResult createResult = await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [createChange]), cancellationToken);
            Assert.Equal(entityId, Assert.Single(createResult.PersistedMeasurementEntityIds));

            PersistedImagingMeasurement created = Assert.Single(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
            AnnotationMeasurementData createdData = Assert.IsType<AnnotationMeasurementData>(created.Data);
            Assert.Equal("First line\nSecond line", createdData.Text);
            Assert.Equal(10, createdData.Location.X);
            Assert.Equal(20, createdData.Location.Y);
            Assert.Equal(12, created.FrameIndex);

            var updatedData = new AnnotationMeasurementData { Location = new Point2D { X = 30, Y = 40 }, Text = "Updated annotation" };
            var modifyChange = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Modified, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Annotation, updatedData, "Updated title", "Updated description", 12);
            await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [modifyChange]), cancellationToken);

            PersistedImagingMeasurement updated = Assert.Single(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
            AnnotationMeasurementData loadedData = Assert.IsType<AnnotationMeasurementData>(updated.Data);
            Assert.Equal("Updated annotation", loadedData.Text);
            Assert.Equal(30, loadedData.Location.X);
            Assert.Equal(40, loadedData.Location.Y);
            Assert.Equal(entityId, updated.EntityId);
            Assert.Equal(12, updated.FrameIndex);

            var deleteChange = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Deleted, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Annotation, null, null, null, 12);
            ImagingSessionPersistenceSaveResult deleteResult = await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [deleteChange]), cancellationToken);
            Assert.Equal(entityId, Assert.Single(deleteResult.PersistedMeasurementEntityIds));
            Assert.DoesNotContain(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), measurement => measurement.EntityId == entityId);
        }

        private sealed class TestPersistenceContext
        {
            internal const string StudyInstanceUid = "polygon-study";
            internal const string SeriesInstanceUid = "polygon-series";
            internal const string SopInstanceUid = "polygon-instance";
            internal const int UserId = 1;

            private TestPersistenceContext(IImagingSessionPersistenceService imagingSession, IMeasurementRepository measurementRepository, IReviewRepository reviewRepository, int instanceId)
            {
                ImagingSession = imagingSession;
                MeasurementRepository = measurementRepository;
                ReviewRepository = reviewRepository;
                InstanceId = instanceId;
            }

            internal IImagingSessionPersistenceService ImagingSession { get; }
            internal int InstanceId { get; }
            internal IMeasurementRepository MeasurementRepository { get; }
            internal IReviewRepository ReviewRepository { get; }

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
                persistenceBase.Setup(value => value.ExecuteAsync("Review.Add", It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
                    .Returns((string _, Func<CancellationToken, Task> action, CancellationToken token) => action(token));
                IReviewRepository reviewRepository = MarcusRunge.Mopr.Workbench.Services.Persistence.Implementations.ReviewRepository.Create(persistenceBase.Object, CreationLifetime.Scoped) ?? throw new InvalidOperationException("The review repository could not be created.");
                return new TestPersistenceContext(imagingSession, measurementRepository, reviewRepository, instanceId);
            }
        }
    }
}
