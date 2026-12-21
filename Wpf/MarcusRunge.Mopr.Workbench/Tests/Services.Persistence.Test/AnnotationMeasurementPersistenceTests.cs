using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Identity;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Review.Implementations;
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

            // Updating a referenced measurement must preserve its identity and existing review thread.
            var updatedData = new AnnotationMeasurementData { Location = new Point2D { X = 30, Y = 40 }, Text = "Updated review candidate" };
            var update = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Modified, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Annotation, updatedData, "Updated finding", null, 12);
            await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [update]), cancellationToken);
            await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [update]), cancellationToken);

            PersistedImagingMeasurement persisted = Assert.Single(await context.ImagingSession.LoadMeasurementsAsync(TestPersistenceContext.StudyInstanceUid, cancellationToken), value => value.EntityId == entityId);
            Assert.Equal(entityId, persisted.EntityId);
            Assert.Equal("Updated review candidate", Assert.IsType<AnnotationMeasurementData>(persisted.Data).Text);
            ReviewThread reviewAfterUpdate = Assert.IsType<ReviewThread>(await context.ReviewRepository.GetAsync(threadId, cancellationToken));
            Assert.Equal(threadId, reviewAfterUpdate.Id);
            Assert.Equal(entityId, reviewAfterUpdate.Subject.SubjectEntityId);
            Assert.Equal("Please verify", Assert.Single(reviewAfterUpdate.Comments).Text);
        }

        [Theory]
        [InlineData(MeasurementType.Length)]
        [InlineData(MeasurementType.Angle)]
        [InlineData(MeasurementType.Ellipse)]
        [InlineData(MeasurementType.Rectangle)]
        [InlineData(MeasurementType.Polygon)]
        [InlineData(MeasurementType.Freehand)]
        [InlineData(MeasurementType.Annotation)]
        public async Task Persisted_Measurement_Should_Create_Review_Through_ReviewService_And_Reload_Both(MeasurementType measurementType)
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            TestPersistenceContext context = await TestPersistenceContext.CreateAsync(cancellationToken);
            Guid entityId = Guid.NewGuid();
            MeasurementData data = CreateReviewCandidateData(measurementType);
            var change = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Created, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, measurementType, data, "Review through service", null, 12);
            await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [change]), cancellationToken);

            var users = new Mock<IUserRepository>(MockBehavior.Strict);
            users.Setup(repository => repository.GetByIdAsync(TestPersistenceContext.UserId, It.IsAny<CancellationToken>())).ReturnsAsync(new User { Id = TestPersistenceContext.UserId, IsActive = true });
            var currentUser = new Mock<ICurrentUserContext>();
            currentUser.Setup(value => value.GetCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new CurrentUser(TestPersistenceContext.UserId, "review-test", "Review", "Tester", "RT", true));
            var identity = new Mock<IIdentityService>();
            identity.SetupGet(value => value.CurrentUserContext).Returns(currentUser.Object);
            var application = new Mock<IApplication>();
            application.SetupGet(value => value.IdentityService).Returns(identity.Object);
            var persistence = new Mock<IPersistence>();
            persistence.SetupGet(value => value.Measurement).Returns(context.MeasurementRepository);
            persistence.SetupGet(value => value.Review).Returns(context.ReviewRepository);
            persistence.SetupGet(value => value.User).Returns(users.Object);
            var reviewBase = new Mock<IReviewBase>();
            reviewBase.SetupGet(value => value.Application).Returns(application.Object);
            reviewBase.SetupGet(value => value.Persistence).Returns(persistence.Object);
            IReviewService service = ReviewService.Create(reviewBase.Object, CreationLifetime.Scoped) ?? throw new InvalidOperationException("Review service could not be created.");

            var subject = new ReviewSubjectReference { SubjectType = ReviewSubjectType.Measurement, SubjectEntityId = entityId, StudyInstanceUid = TestPersistenceContext.StudyInstanceUid, SeriesInstanceUid = TestPersistenceContext.SeriesInstanceUid, SopInstanceUid = TestPersistenceContext.SopInstanceUid, FrameIndex = 12 };
            var request = new CreateReviewThreadRequest { Subject = subject, SubjectDisplayTextSnapshot = "Review through service", InitialComment = "Please verify", AssignedToUserId = TestPersistenceContext.UserId };
            ReviewThread created = await service.CreateThreadAsync(request, cancellationToken);

            ReviewThread reloaded = Assert.IsType<ReviewThread>(await context.ReviewRepository.GetAsync(created.Id, cancellationToken));
            Measurement measurement = Assert.IsType<Measurement>(await context.MeasurementRepository.GetByEntityIdAsync(reloaded.Subject.SubjectEntityId, cancellationToken));
            Assert.Equal(entityId, measurement.EntityId);
            Assert.Equal(measurementType, measurement.MeasurementType);
            Assert.Equal(entityId, reloaded.Subject.SubjectEntityId);
            Assert.Equal(subject.StudyInstanceUid, reloaded.Subject.StudyInstanceUid);
            Assert.Equal(subject.SeriesInstanceUid, reloaded.Subject.SeriesInstanceUid);
            Assert.Equal(subject.SopInstanceUid, reloaded.Subject.SopInstanceUid);
            Assert.Equal(subject.FrameIndex, reloaded.Subject.FrameIndex);
            Assert.Equal("Please verify", Assert.Single(reloaded.Comments).Text);
        }

        [Fact]
        public void ReviewThread_Measurement_Reference_Should_Have_Relational_Foreign_Key()
        {
            // A repository-level existence check cannot prevent a concurrent delete/insert race.
            using var context = new PersistenceDbContext(new DbContextOptionsBuilder<PersistenceDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            var reviewEntity = context.Model.FindEntityType(typeof(ReviewThreadEntity)) ?? throw new InvalidOperationException("ReviewThreadEntity is not mapped.");
            bool hasMeasurementForeignKey = reviewEntity.GetForeignKeys().Any(key => key.Properties.Any(property => property.Name == nameof(ReviewThreadEntity.SubjectEntityId)) && key.PrincipalEntityType.ClrType == typeof(Measurement));
            Assert.True(hasMeasurementForeignKey, "R7 reproduction: ReviewThreads.SubjectEntityId has no relational FK to Measurements. Concurrent delete/create is not protected by the database.");
        }

        [Fact]
        public async Task DeleteMeasurement_With_Existing_Review_Should_Reject_Deletion_And_Preserve_Both_Records()
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            TestPersistenceContext context = await TestPersistenceContext.CreateAsync(cancellationToken);
            Guid entityId = Guid.NewGuid();
            var data = new AnnotationMeasurementData { Location = new Point2D { X = 10, Y = 20 }, Text = "Referenced annotation" };
            var create = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Created, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Annotation, data, "Referenced", null, 12);
            await context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [create]), cancellationToken);

            Guid threadId = Guid.NewGuid();
            DateTime now = DateTime.UtcNow;
            var subject = new ReviewSubjectReference { SubjectType = ReviewSubjectType.Measurement, SubjectEntityId = entityId, StudyInstanceUid = TestPersistenceContext.StudyInstanceUid, SeriesInstanceUid = TestPersistenceContext.SeriesInstanceUid, SopInstanceUid = TestPersistenceContext.SopInstanceUid, FrameIndex = 12 };
            var thread = new ReviewThread { Id = threadId, Subject = subject, SubjectDisplayTextSnapshot = "Referenced", State = ReviewState.Open, Priority = ReviewPriority.Normal, CreatedByUserId = TestPersistenceContext.UserId, CreatedAtUtc = now, Version = 1, Comments = [new ReviewComment { Id = Guid.NewGuid(), ThreadId = threadId, AuthorUserId = TestPersistenceContext.UserId, CreatedAtUtc = now, Text = "Preserve this review" }] };
            await context.ReviewRepository.AddAsync(thread, cancellationToken);

            var delete = new ImagingMeasurementPersistenceChange(entityId, ImagingSessionChangeState.Deleted, TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.SeriesInstanceUid, TestPersistenceContext.SopInstanceUid, MeasurementType.Annotation, null, null, null, 12);
            await Assert.ThrowsAsync<InvalidOperationException>(() => context.ImagingSession.SaveAsync(new ImagingSessionPersistenceSaveRequest(TestPersistenceContext.StudyInstanceUid, TestPersistenceContext.UserId, [delete]), cancellationToken));

            Assert.NotNull(await context.MeasurementRepository.GetByEntityIdAsync(entityId, cancellationToken));
            ReviewThread preserved = Assert.IsType<ReviewThread>(await context.ReviewRepository.GetAsync(threadId, cancellationToken));
            Assert.Equal(entityId, preserved.Subject.SubjectEntityId);
            Assert.Equal("Preserve this review", Assert.Single(preserved.Comments).Text);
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

        private static MeasurementData CreateReviewCandidateData(MeasurementType type) => type switch
        {
            MeasurementType.Length => new LengthMeasurementData { StartPoint = new Point2D { X = 1, Y = 2 }, EndPoint = new Point2D { X = 4, Y = 6 } },
            MeasurementType.Angle => new AngleMeasurementData { Vertex = new Point2D { X = 2, Y = 2 }, Point1 = new Point2D { X = 1, Y = 1 }, Point2 = new Point2D { X = 3, Y = 1 } },
            MeasurementType.Ellipse => new EllipseMeasurementData { Center = new Point2D { X = 5, Y = 5 }, Width = 4, Height = 3 },
            MeasurementType.Rectangle => new RectangleMeasurementData { Center = new Point2D { X = 5, Y = 5 }, Width = 4, Height = 3 },
            MeasurementType.Polygon => new PolygonMeasurementData { Points = [new Point2D { X = 1, Y = 1 }, new Point2D { X = 5, Y = 1 }, new Point2D { X = 3, Y = 4 }] },
            MeasurementType.Freehand => new FreehandMeasurementData { Points = [new Point2D { X = 1, Y = 1 }, new Point2D { X = 2, Y = 3 }, new Point2D { X = 4, Y = 5 }] },
            MeasurementType.Annotation => new AnnotationMeasurementData { Location = new Point2D { X = 10, Y = 20 }, Text = "Review through service" },
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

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
