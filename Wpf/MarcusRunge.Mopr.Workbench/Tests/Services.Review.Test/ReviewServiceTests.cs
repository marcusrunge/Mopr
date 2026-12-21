using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Identity;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using MarcusRunge.Mopr.Workbench.Services.Review.Implementations;
using Moq;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Test
{
    public sealed class ReviewServiceTests
    {
        [Fact]
        public async Task CreateThreadAsync_Should_Create_Initial_Comment_And_Response_Assignment()
        {
            var context = new ReviewServiceTestContext();
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            var request = new CreateReviewThreadRequest { Subject = ReviewServiceTestContext.Subject, SubjectDisplayTextSnapshot = "Length 12.4 mm", InitialComment = " Please verify. ", Priority = ReviewPriority.High, AssignedToUserId = 2, ResponseRequiredFromUserId = 2 };

            ReviewThread thread = await context.Service.CreateThreadAsync(request, cancellationToken);

            Assert.Equal(ReviewState.Open, thread.State);
            Assert.Equal(1, thread.CreatedByUserId);
            Assert.Equal(2, thread.AssignedToUserId);
            Assert.Equal(2, thread.ResponseRequiredFromUserId);
            Assert.Equal("Please verify.", Assert.Single(thread.Comments).Text);
            context.Repository.Verify(repository => repository.AddAsync(thread, cancellationToken), Times.Once);
        }

        [Fact]
        public async Task CreateThreadAsync_Should_Not_Notify_Review_Change_When_Repository_Fails()
        {
            var context = new ReviewServiceTestContext();
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            var request = new CreateReviewThreadRequest { Subject = ReviewServiceTestContext.Subject, SubjectDisplayTextSnapshot = "Annotation", InitialComment = "Please verify.", AssignedToUserId = 2 };
            var failure = new InvalidOperationException("Simulated review persistence failure.");
            context.Repository.Setup(repository => repository.AddAsync(It.IsAny<ReviewThread>(), cancellationToken)).ThrowsAsync(failure);
            int notifications = 0;
            context.Service.ReviewChanged += () => notifications++;

            InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.CreateThreadAsync(request, cancellationToken));

            Assert.Same(failure, exception);
            Assert.Equal(0, notifications);
            context.Repository.Verify(repository => repository.AddAsync(It.IsAny<ReviewThread>(), cancellationToken), Times.Once());
        }

        [Fact]
        public async Task CreateThreadAsync_Should_Propagate_Cancellation_From_Review_Persistence()
        {
            var context = new ReviewServiceTestContext();
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            var request = new CreateReviewThreadRequest { Subject = ReviewServiceTestContext.Subject, SubjectDisplayTextSnapshot = "Annotation", InitialComment = "Please verify.", AssignedToUserId = 2 };
            context.Repository.Setup(repository => repository.AddAsync(It.IsAny<ReviewThread>(), cancellationToken)).ThrowsAsync(new OperationCanceledException(cancellationToken));
            int notifications = 0;
            context.Service.ReviewChanged += () => notifications++;

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.Service.CreateThreadAsync(request, cancellationToken));

            Assert.Equal(0, notifications);
            context.Repository.Verify(repository => repository.AddAsync(It.IsAny<ReviewThread>(), cancellationToken), Times.Once());
        }

        [Fact]
        public async Task CreateThreadAsync_Should_Reject_Unpersisted_Measurement_Without_Creating_Orphan_Review()
        {
            var context = new ReviewServiceTestContext();
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            context.Measurements.Setup(repository => repository.GetByEntityIdAsync(ReviewServiceTestContext.Subject.SubjectEntityId, cancellationToken)).ReturnsAsync((Measurement?)null);
            var request = new CreateReviewThreadRequest { Subject = ReviewServiceTestContext.Subject, SubjectDisplayTextSnapshot = "Annotation", InitialComment = "Please verify.", AssignedToUserId = 2 };

            // The current review contract requires a persisted measurement before creating a thread.
            InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.CreateThreadAsync(request, cancellationToken));

            Assert.Contains(ReviewServiceTestContext.Subject.SubjectEntityId.ToString(), exception.Message, StringComparison.Ordinal);
            context.Measurements.Verify(repository => repository.GetByEntityIdAsync(ReviewServiceTestContext.Subject.SubjectEntityId, cancellationToken), Times.Once);
            context.Repository.Verify(repository => repository.AddAsync(It.IsAny<ReviewThread>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task AddCommentAsync_Should_Return_Response_Responsibility_To_Creator()
        {
            var context = new ReviewServiceTestContext(userId: 2);
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            ReviewThread existing = ReviewServiceTestContext.CreateThread(responseRequiredFromUserId: 2);
            context.Repository.Setup(repository => repository.GetAsync(existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
            context.Repository.Setup(repository => repository.UpdateAsync(It.IsAny<ReviewThread>(), existing.Version, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

            ReviewThread updated = await context.Service.AddCommentAsync(new AddReviewCommentRequest { ThreadId = existing.Id, Text = "Checked.", ExpectedVersion = existing.Version }, cancellationToken);

            Assert.Equal(existing.CreatedByUserId, updated.ResponseRequiredFromUserId);
            Assert.Equal(2, updated.Version);
            Assert.Equal(2, updated.Comments.Count);
        }

        [Fact]
        public async Task ChangeStateAsync_Should_Reject_Stale_Version()
        {
            var context = new ReviewServiceTestContext();
            ReviewThread existing = ReviewServiceTestContext.CreateThread();
            existing.Version = 3;
            context.Repository.Setup(repository => repository.GetAsync(existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

            await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.ChangeStateAsync(new ChangeReviewStateRequest { ThreadId = existing.Id, NewState = ReviewState.Resolved, ExpectedVersion = 2 }, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task GetResponseRequiredForCurrentUserAsync_Should_Use_Persistent_User_Id()
        {
            var context = new ReviewServiceTestContext(userId: 42);
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            context.Repository.Setup(repository => repository.GetResponseRequiredForUserAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync([]);

            Assert.Empty(await context.Service.GetResponseRequiredForCurrentUserAsync(cancellationToken));

            context.Repository.Verify(repository => repository.GetResponseRequiredForUserAsync(42, cancellationToken), Times.Once);
        }

        [Theory]
        [InlineData("wrong-study", "series", "instance", 3)]
        [InlineData("study", "wrong-series", "instance", 3)]
        [InlineData("study", "series", "wrong-instance", 3)]
        [InlineData("study", "series", "instance", 4)]
        public async Task CreateThreadAsync_Should_Reject_Mismatched_Dicom_Context(string studyUid, string seriesUid, string sopUid, int frameIndex)
        {
            var context = new ReviewServiceTestContext();
            var request = new CreateReviewThreadRequest { Subject = ReviewServiceTestContext.Subject with { StudyInstanceUid = studyUid, SeriesInstanceUid = seriesUid, SopInstanceUid = sopUid, FrameIndex = frameIndex }, SubjectDisplayTextSnapshot = "Measurement", InitialComment = "Please verify." };

            await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.CreateThreadAsync(request, TestContext.Current.CancellationToken));

            context.Repository.Verify(repository => repository.AddAsync(It.IsAny<ReviewThread>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task CreateThreadAsync_Should_Reject_Inactive_Response_User()
        {
            var context = new ReviewServiceTestContext();
            context.Users.Setup(repository => repository.GetByIdAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(new User { Id = 2, IsActive = false });
            var request = new CreateReviewThreadRequest { Subject = ReviewServiceTestContext.Subject, SubjectDisplayTextSnapshot = "Measurement", InitialComment = "Please verify.", ResponseRequiredFromUserId = 2 };

            await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.CreateThreadAsync(request, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task RequestResponseAsync_Should_Reject_Missing_User()
        {
            var context = new ReviewServiceTestContext();
            context.Users.Setup(repository => repository.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
            var request = new RequestReviewResponseRequest { ThreadId = Guid.NewGuid(), RequestedUserId = 99, ExpectedVersion = 1 };

            await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.RequestResponseAsync(request, TestContext.Current.CancellationToken));

            context.Repository.Verify(repository => repository.UpdateAsync(It.IsAny<ReviewThread>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task AssignAsync_Should_Allow_Removing_Assignment()
        {
            const int currentUserId = 1;

            CancellationToken cancellationToken = TestContext.Current.CancellationToken;

            var context = new ReviewServiceTestContext();

            ReviewThread existing = ReviewServiceTestContext.CreateThread();

            existing.AssignedToUserId = 2;

            context.Repository.Setup(repository => repository.GetAsync(existing.Id, cancellationToken)).ReturnsAsync(existing);

            context.Repository.Setup(repository => repository.UpdateAsync(It.Is<ReviewThread>(thread => thread.Id == existing.Id && thread.AssignedToUserId == null && thread.Version == existing.Version + 1), existing.Version, It.Is<IReadOnlyList<ReviewEvent>>(auditEvents => auditEvents.Count == 1 && auditEvents[0].EventType == ReviewEventType.AssigneeChanged && auditEvents[0].ActorUserId == currentUserId && auditEvents[0].AffectedUserId == null && auditEvents[0].PreviousValue == "2" && auditEvents[0].NewValue == null && auditEvents[0].ThreadVersion == existing.Version + 1), cancellationToken)).Returns(Task.CompletedTask);

            ReviewThread result = await context.Service.AssignAsync(new AssignReviewRequest
            {
                ThreadId = existing.Id,
                AssignedToUserId = null,
                ExpectedVersion = existing.Version
            },
                    cancellationToken);

            Assert.Null(result.AssignedToUserId);

            Assert.Equal(existing.Version + 1, result.Version);

            context.Repository.Verify(repository => repository.UpdateAsync(It.Is<ReviewThread>(thread => thread.Id == existing.Id && thread.AssignedToUserId == null && thread.Version == existing.Version + 1), existing.Version, It.Is<IReadOnlyList<ReviewEvent>>(auditEvents => auditEvents.Count == 1 && auditEvents[0].EventType == ReviewEventType.AssigneeChanged && auditEvents[0].ActorUserId == currentUserId && auditEvents[0].AffectedUserId == null && auditEvents[0].PreviousValue == "2" && auditEvents[0].NewValue == null && auditEvents[0].ThreadVersion == existing.Version + 1), cancellationToken), Times.Once);
        }

        private sealed class ReviewServiceTestContext
        {
            internal static readonly ReviewSubjectReference Subject = new() { SubjectType = ReviewSubjectType.Measurement, SubjectEntityId = Guid.NewGuid(), StudyInstanceUid = "study", SeriesInstanceUid = "series", SopInstanceUid = "instance", FrameIndex = 3 };

            internal ReviewServiceTestContext(int userId = 1)
            {
                var userContext = new Mock<ICurrentUserContext>();
                userContext.Setup(value => value.GetCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new CurrentUser(userId, $"user{userId}", "Test", "User", $"TU{userId}", true));
                Measurements = new Mock<IMeasurementRepository>(MockBehavior.Strict);
                Users = new Mock<IUserRepository>(MockBehavior.Strict);
                Repository = new Mock<IReviewRepository>(MockBehavior.Strict);
                Measurements.Setup(repository => repository.GetByEntityIdAsync(Subject.SubjectEntityId, It.IsAny<CancellationToken>())).ReturnsAsync(CreateMeasurement());
                Users.Setup(repository => repository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync((int id, CancellationToken _) => new User { Id = id, IsActive = true });
                Repository.Setup(repository => repository.AddAsync(It.IsAny<ReviewThread>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
                var identityService = new Mock<IIdentityService>();
                identityService.SetupGet(value => value.CurrentUserContext).Returns(userContext.Object);
                var application = new Mock<IApplication>();
                application.SetupGet(value => value.IdentityService).Returns(identityService.Object);
                var persistence = new Mock<IPersistence>();
                persistence.SetupGet(value => value.Review).Returns(Repository.Object);
                persistence.SetupGet(value => value.Measurement).Returns(Measurements.Object);
                persistence.SetupGet(value => value.User).Returns(Users.Object);
                var reviewBase = new Mock<IReviewBase>();
                reviewBase.SetupGet(value => value.Application).Returns(application.Object);
                reviewBase.SetupGet(value => value.Persistence).Returns(persistence.Object);
                Service = ReviewService.Create(reviewBase.Object, CreationLifetime.Scoped) ?? throw new InvalidOperationException("The review service could not be created for the test.");
            }

            internal Mock<IMeasurementRepository> Measurements { get; }
            internal Mock<IReviewRepository> Repository { get; }
            internal IReviewService Service { get; }
            internal Mock<IUserRepository> Users { get; }

            private static Measurement CreateMeasurement() => new()
            {
                EntityId = Subject.SubjectEntityId,
                FrameIndex = 3,
                Instance = new Instance { SopInstanceUid = "instance", Series = new Series { SeriesInstanceUid = "series", Study = new Study { StudyInstanceUid = "study" } } }
            };

            internal static ReviewThread CreateThread(int? responseRequiredFromUserId = null)
            {
                Guid id = Guid.NewGuid();
                DateTime createdAtUtc = DateTime.UtcNow;
                return new ReviewThread { Id = id, Subject = Subject, SubjectDisplayTextSnapshot = "Measurement", State = ReviewState.Open, Priority = ReviewPriority.Normal, CreatedByUserId = 1, CreatedAtUtc = createdAtUtc, ResponseRequiredFromUserId = responseRequiredFromUserId, Version = 1, Comments = [new ReviewComment { Id = Guid.NewGuid(), ThreadId = id, AuthorUserId = 1, CreatedAtUtc = createdAtUtc, Text = "Question" }] };
            }
        }
    }
}
