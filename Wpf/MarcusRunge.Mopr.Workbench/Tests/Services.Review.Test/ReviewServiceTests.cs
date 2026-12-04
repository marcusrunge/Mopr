using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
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
            CancellationToken cancellationToken = Xunit.TestContext.Current.CancellationToken;
            var request = new CreateReviewThreadRequest { Subject = ReviewServiceTestContext.Subject, SubjectDisplayTextSnapshot = "Length 12.4 mm", InitialComment = " Please verify. ", Priority = ReviewPriority.High, ResponseRequiredFromUserId = 2 };

            ReviewThread thread = await context.Service.CreateThreadAsync(request, cancellationToken);

            Assert.Equal(ReviewState.Open, thread.State);
            Assert.Equal(1, thread.CreatedByUserId);
            Assert.Equal(2, thread.ResponseRequiredFromUserId);
            Assert.Equal("Please verify.", Assert.Single(thread.Comments).Text);
            context.Repository.Verify(repository => repository.AddAsync(thread, cancellationToken), Times.Once);
        }

        [Fact]
        public async Task AddCommentAsync_Should_Return_Response_Responsibility_To_Creator()
        {
            var context = new ReviewServiceTestContext(userId: 2);
            CancellationToken cancellationToken = Xunit.TestContext.Current.CancellationToken;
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

            await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.ChangeStateAsync(new ChangeReviewStateRequest { ThreadId = existing.Id, NewState = ReviewState.Resolved, ExpectedVersion = 2 }, Xunit.TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task GetResponseRequiredForCurrentUserAsync_Should_Use_Persistent_User_Id()
        {
            var context = new ReviewServiceTestContext(userId: 42);
            CancellationToken cancellationToken = Xunit.TestContext.Current.CancellationToken;
            context.Repository.Setup(repository => repository.GetResponseRequiredForUserAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync([]);

            Assert.Empty(await context.Service.GetResponseRequiredForCurrentUserAsync(cancellationToken));

            context.Repository.Verify(repository => repository.GetResponseRequiredForUserAsync(42, cancellationToken), Times.Once);
        }

        private sealed class ReviewServiceTestContext
        {
            internal static readonly ReviewSubjectReference Subject = new() { SubjectType = ReviewSubjectType.Measurement, SubjectEntityId = Guid.NewGuid(), StudyInstanceUid = "study", SeriesInstanceUid = "series", SopInstanceUid = "instance", FrameIndex = 3 };

            internal ReviewServiceTestContext(int userId = 1)
            {
                var userContext = new Mock<ICurrentUserContext>();
                userContext.Setup(value => value.GetCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new CurrentUser(userId, $"user{userId}", "Test", "User", $"TU{userId}", true));
                Repository = new Mock<IReviewRepository>(MockBehavior.Strict);
                Repository.Setup(repository => repository.AddAsync(It.IsAny<ReviewThread>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
                Service = new ReviewService(userContext.Object, Repository.Object);
            }

            internal Mock<IReviewRepository> Repository { get; }
            internal ReviewService Service { get; }

            internal static ReviewThread CreateThread(int? responseRequiredFromUserId = null)
            {
                Guid id = Guid.NewGuid();
                DateTime createdAtUtc = DateTime.UtcNow;
                return new ReviewThread { Id = id, Subject = Subject, SubjectDisplayTextSnapshot = "Measurement", State = ReviewState.Open, Priority = ReviewPriority.Normal, CreatedByUserId = 1, CreatedAtUtc = createdAtUtc, ResponseRequiredFromUserId = responseRequiredFromUserId, Version = 1, Comments = [new ReviewComment { Id = Guid.NewGuid(), ThreadId = id, AuthorUserId = 1, CreatedAtUtc = createdAtUtc, Text = "Question" }] };
            }
        }
    }
}
