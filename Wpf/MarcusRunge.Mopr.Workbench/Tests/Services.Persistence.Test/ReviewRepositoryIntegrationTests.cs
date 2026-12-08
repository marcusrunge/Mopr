using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contexts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Implementations;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Test
{
    public sealed class ReviewRepositoryIntegrationTests
    {
        [Fact]
        public async Task ReviewRepository_Should_Persist_MultiUser_Discussion_Response_Assignment_State_And_Audit()
        {
            CancellationToken cancellationToken = Xunit.TestContext.Current.CancellationToken;
            await using TestContext context = await TestContext.CreateAsync(cancellationToken);
            ReviewThread original = TestContext.CreateThread();
            await context.Repository.AddAsync(original, cancellationToken);
            ReviewThread persisted = Assert.IsType<ReviewThread>(await context.Repository.GetAsync(original.Id, cancellationToken));
            Assert.Equal(TestContext.CreatorUserId, persisted.CreatedByUserId);
            Assert.Equal(TestContext.ReviewerUserId, persisted.ResponseRequiredFromUserId);
            Assert.Equal("Please verify this measurement.", Assert.Single(persisted.Comments).Text);
            Assert.Equal(1, persisted.Version);
            IReadOnlyList<ReviewThread> reviewerWorkItems = await context.Repository.GetResponseRequiredForUserAsync(TestContext.ReviewerUserId, cancellationToken);
            Assert.Equal(original.Id, Assert.Single(reviewerWorkItems).Id);
            Assert.Empty(await context.Repository.GetResponseRequiredForUserAsync(TestContext.ObserverUserId, cancellationToken));
            ReviewThread reviewerSnapshot = Assert.IsType<ReviewThread>(await context.Repository.GetAsync(original.Id, cancellationToken));
            ReviewThread observerStaleSnapshot = Assert.IsType<ReviewThread>(await context.Repository.GetAsync(original.Id, cancellationToken));
            ReviewComment reviewerAnswer = TestContext.CreateComment(reviewerSnapshot.Id, TestContext.ReviewerUserId, "The measurement is correct.");
            ReviewThread answered = reviewerSnapshot with
            {
                State = ReviewState.InProgress,
                ResponseRequiredFromUserId = TestContext.CreatorUserId,
                Version = reviewerSnapshot.Version + 1,
                Comments = [.. reviewerSnapshot.Comments, reviewerAnswer]
            };
            await context.Repository.UpdateAsync(answered, reviewerSnapshot.Version, cancellationToken);
            ReviewThread persistedAnswer = Assert.IsType<ReviewThread>(await context.Repository.GetAsync(original.Id, cancellationToken));
            Assert.Equal(2, persistedAnswer.Version);
            Assert.Equal(TestContext.CreatorUserId, persistedAnswer.ResponseRequiredFromUserId);
            Assert.Collection(persistedAnswer.Comments,
                comment => { Assert.Equal(TestContext.CreatorUserId, comment.AuthorUserId); Assert.Equal("Please verify this measurement.", comment.Text); },
                comment => { Assert.Equal(TestContext.ReviewerUserId, comment.AuthorUserId); Assert.Equal("The measurement is correct.", comment.Text); });
            Assert.Empty(await context.Repository.GetResponseRequiredForUserAsync(TestContext.ReviewerUserId, cancellationToken));
            Assert.Equal(original.Id, Assert.Single(await context.Repository.GetResponseRequiredForUserAsync(TestContext.CreatorUserId, cancellationToken)).Id);
            ReviewThread staleObserverUpdate = observerStaleSnapshot with { AssignedToUserId = TestContext.ObserverUserId, Version = observerStaleSnapshot.Version + 1 };
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.Repository.UpdateAsync(staleObserverUpdate, observerStaleSnapshot.Version, cancellationToken));
            ReviewThread afterConflict = Assert.IsType<ReviewThread>(await context.Repository.GetAsync(original.Id, cancellationToken));
            Assert.Null(afterConflict.AssignedToUserId);
            Assert.Equal(2, afterConflict.Version);
            Assert.Equal(2, afterConflict.Comments.Count);
            DateTime resolvedAtUtc = DateTime.UtcNow;
            ReviewThread resolved = afterConflict with
            {
                State = ReviewState.Resolved,
                ResponseRequiredFromUserId = null,
                ResolvedByUserId = TestContext.CreatorUserId,
                ResolvedAtUtc = resolvedAtUtc,
                Version = afterConflict.Version + 1
            };
            await context.Repository.UpdateAsync(resolved, afterConflict.Version, cancellationToken);
            ReviewThread final = Assert.IsType<ReviewThread>(await context.Repository.GetAsync(original.Id, cancellationToken));
            Assert.Equal(ReviewState.Resolved, final.State);
            Assert.Equal(TestContext.CreatorUserId, final.ResolvedByUserId);
            Assert.Equal(resolvedAtUtc, final.ResolvedAtUtc);
            Assert.Null(final.ResponseRequiredFromUserId);
            Assert.Equal(3, final.Version);
            Assert.Empty(await context.Repository.GetResponseRequiredForUserAsync(TestContext.CreatorUserId, cancellationToken));
            await using PersistenceDbContext verificationContext = context.CreateDbContext();
            List<ReviewEventEntity> events = await verificationContext.ReviewEvents.AsNoTracking().Where(value => value.ReviewThread.EntityId == original.Id).OrderBy(value => value.OccurredAtUtc).ToListAsync(cancellationToken);
            Assert.Collection(events,
                value => { Assert.Equal("Created", value.EventType); Assert.Equal(TestContext.CreatorUserId, value.ActorUserId); Assert.Contains("\"Version\":1", value.DataJson); },
                value => { Assert.Equal("ResponseRequested", value.EventType); Assert.Equal(TestContext.CreatorUserId, value.ActorUserId); Assert.Contains($"\"AffectedUserId\":{TestContext.CreatorUserId}", value.DataJson); Assert.Contains("\"Version\":2", value.DataJson); },
                value => { Assert.Equal("StateChanged", value.EventType); Assert.Equal(TestContext.CreatorUserId, value.ActorUserId); Assert.Contains("\"PreviousValue\":\"Open\"", value.DataJson); Assert.Contains("\"NewValue\":\"InProgress\"", value.DataJson); Assert.Contains("\"Version\":2", value.DataJson); },
                value => { Assert.Equal("CommentAdded", value.EventType); Assert.Equal(TestContext.ReviewerUserId, value.ActorUserId); Assert.Contains($"\"RelatedEntityId\":\"{reviewerAnswer.Id}\"", value.DataJson); Assert.Contains("\"Version\":2", value.DataJson); },
                value => { Assert.Equal("ResponseRequested", value.EventType); Assert.Equal(TestContext.CreatorUserId, value.ActorUserId); Assert.Contains($"\"PreviousValue\":\"{TestContext.CreatorUserId}\"", value.DataJson); Assert.Contains("\"NewValue\":null", value.DataJson); Assert.Contains("\"Version\":3", value.DataJson); },
                value => { Assert.Equal("StateChanged", value.EventType); Assert.Equal(TestContext.CreatorUserId, value.ActorUserId); Assert.Contains("\"PreviousValue\":\"InProgress\"", value.DataJson); Assert.Contains("\"NewValue\":\"Resolved\"", value.DataJson); Assert.Contains("\"Version\":3", value.DataJson); });
        }

        [Fact]
        public async Task ReviewRepository_Should_Isolate_Subjects_Including_Frame_Index()
        {
            CancellationToken cancellationToken = Xunit.TestContext.Current.CancellationToken;
            await using TestContext context = await TestContext.CreateAsync(cancellationToken);
            ReviewThread frameThree = TestContext.CreateThread(frameIndex: 3);
            ReviewThread frameFour = TestContext.CreateThread(frameIndex: 4);
            await context.Repository.AddAsync(frameThree, cancellationToken);
            await context.Repository.AddAsync(frameFour, cancellationToken);
            IReadOnlyList<ReviewThread> results = await context.Repository.GetForSubjectAsync(frameThree.Subject, cancellationToken);
            Assert.Equal(frameThree.Id, Assert.Single(results).Id);
        }

        [Fact]
        public async Task ReviewRepository_Should_Update_Existing_Participant_Without_Duplicate_Key()
        {
            CancellationToken cancellationToken = Xunit.TestContext.Current.CancellationToken;
            await using TestContext context = await TestContext.CreateAsync(cancellationToken);
            ReviewParticipant participant = new()
            {
                Id = Guid.NewGuid(),
                UserId = TestContext.CreatorUserId,
                Role = ReviewParticipantRole.Creator,
                IncludeInMyReviews = true,
                AddedAtUtc = DateTime.UtcNow,
                AddedByUserId = TestContext.CreatorUserId
            };
            ReviewThread original = TestContext.CreateThread() with { Participants = [participant] };
            await context.Repository.AddAsync(original, cancellationToken);
            ReviewThread persisted = Assert.IsType<ReviewThread>(await context.Repository.GetAsync(original.Id, cancellationToken));
            ReviewParticipant existingParticipant = Assert.Single(persisted.Participants);
            Assert.Equal(participant.Id, existingParticipant.Id);
            ReviewThread updated = persisted with
            {
                AssignedToUserId = TestContext.CreatorUserId,
                Version = persisted.Version + 1,
                Participants = [existingParticipant with { IncludeInMyReviews = false }]
            };
            ReviewEvent auditEvent = new()
            {
                Id = Guid.NewGuid(),
                EventType = ReviewEventType.AssigneeChanged,
                ActorUserId = TestContext.CreatorUserId,
                AffectedUserId = TestContext.CreatorUserId,
                OccurredAtUtc = DateTime.UtcNow,
                PreviousValue = persisted.AssignedToUserId?.ToString(),
                NewValue = TestContext.CreatorUserId.ToString(),
                ThreadVersion = updated.Version
            };
            await context.Repository.UpdateAsync(updated, persisted.Version, [auditEvent], cancellationToken);
            ReviewThread reloaded = Assert.IsType<ReviewThread>(await context.Repository.GetAsync(original.Id, cancellationToken));
            Assert.Equal(TestContext.CreatorUserId, reloaded.AssignedToUserId);
            ReviewParticipant reloadedParticipant = Assert.Single(reloaded.Participants);
            Assert.Equal(existingParticipant.Id, reloadedParticipant.Id);
            Assert.False(reloadedParticipant.IncludeInMyReviews);
            IReadOnlyList<ReviewEvent> events = await context.Repository.GetEventsAsync(original.Id, cancellationToken);
            ReviewEvent persistedAssignmentEvent = Assert.Single(events, value => value.Id == auditEvent.Id);
            Assert.Equal(ReviewEventType.AssigneeChanged, persistedAssignmentEvent.EventType);
            Assert.Equal(TestContext.CreatorUserId, persistedAssignmentEvent.ActorUserId);
            Assert.Equal(TestContext.CreatorUserId, persistedAssignmentEvent.AffectedUserId);
            Assert.Equal(auditEvent.ThreadVersion, persistedAssignmentEvent.ThreadVersion);
        }

        private sealed class TestContext : IAsyncDisposable
        {
            internal const int CreatorUserId = 101;
            internal const int ReviewerUserId = 202;
            internal const int ObserverUserId = 303;
            private readonly DbContextOptions<PersistenceDbContext> _options;

            private TestContext(DbContextOptions<PersistenceDbContext> options, IReviewRepository repository)
            {
                _options = options;
                Repository = repository;
            }

            internal IReviewRepository Repository { get; }
            internal PersistenceDbContext CreateDbContext() => new(_options);
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;

            internal static async Task<TestContext> CreateAsync(CancellationToken cancellationToken)
            {
                var options = new DbContextOptionsBuilder<PersistenceDbContext>().UseInMemoryDatabase($"review-{Guid.NewGuid():N}").Options;
                await using (var context = new PersistenceDbContext(options))
                {
                    context.Users.AddRange(
                        new User { Id = CreatorUserId, LoginName = "review.creator", IsActive = true },
                        new User { Id = ReviewerUserId, LoginName = "review.reviewer", IsActive = true },
                        new User { Id = ObserverUserId, LoginName = "review.observer", IsActive = true });
                    await context.SaveChangesAsync(cancellationToken);
                }
                var persistenceBase = new Mock<IPersistenceBase>(MockBehavior.Strict);
                persistenceBase.Setup(value => value.CreateDbContext()).Returns(() => new PersistenceDbContext(options));
                SetupPersistenceOperation(persistenceBase, "Review.Add");
                SetupPersistenceOperation(persistenceBase, "Review.Update");
                IReviewRepository repository = ReviewRepository.Create(persistenceBase.Object, CreationLifetime.Scoped) ?? throw new InvalidOperationException("The review repository could not be created.");
                return new TestContext(options, repository);
            }

            internal static ReviewThread CreateThread(int frameIndex = 3)
            {
                Guid threadId = Guid.NewGuid();
                DateTime createdAtUtc = DateTime.UtcNow;
                return new ReviewThread
                {
                    Id = threadId,
                    Subject = new ReviewSubjectReference { SubjectType = ReviewSubjectType.Measurement, SubjectEntityId = Guid.NewGuid(), StudyInstanceUid = "1.2.3", SeriesInstanceUid = "1.2.3.4", SopInstanceUid = "1.2.3.4.5", FrameIndex = frameIndex },
                    SubjectDisplayTextSnapshot = "Length 12.4 mm",
                    State = ReviewState.Open,
                    Priority = ReviewPriority.High,
                    CreatedByUserId = CreatorUserId,
                    CreatedAtUtc = createdAtUtc,
                    ResponseRequiredFromUserId = ReviewerUserId,
                    ResponseDueAtUtc = createdAtUtc.AddDays(1),
                    Version = 1,
                    Comments = [CreateComment(threadId, CreatorUserId, "Please verify this measurement.")]
                };
            }

            internal static ReviewComment CreateComment(Guid threadId, int authorUserId, string text) => new() { Id = Guid.NewGuid(), ThreadId = threadId, AuthorUserId = authorUserId, CreatedAtUtc = DateTime.UtcNow, Text = text };

            private static void SetupPersistenceOperation(Mock<IPersistenceBase> persistenceBase, string operation)
            {
                persistenceBase
                    .Setup(value => value.ExecuteAsync(operation, It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
                    .Returns((string _, Func<CancellationToken, Task> action, CancellationToken cancellationToken) => action(cancellationToken));
            }
        }
    }
}
