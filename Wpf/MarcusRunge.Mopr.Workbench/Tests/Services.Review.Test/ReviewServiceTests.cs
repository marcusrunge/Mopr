using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Review.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Review.Enums;
using MarcusRunge.Mopr.Workbench.Services.Review.Implementations;
using MarcusRunge.Mopr.Workbench.Contracts.Review.Models;
using Moq;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Test
{
    public sealed class ReviewServiceTests
    {
        [Fact]
        public async Task CreateThreadAsync_Should_Create_Initial_Comment_And_Response_Assignment()
        {
            var context = new ReviewServiceTestContext();
            ReviewThread thread = await context.Service.CreateThreadAsync(new CreateReviewThreadRequest(ReviewServiceTestContext.Subject, "Length 12.4 mm", " Please verify. ", ReviewPriority.High, ResponseRequiredFromUserId: 2), Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(ReviewState.Open, thread.State);
            Assert.Equal(1, thread.CreatedByUserId);
            Assert.Equal(2, thread.ResponseRequiredFromUserId);
            Assert.Equal("Please verify.", Assert.Single(thread.Comments).Text);
            context.Store.Verify(store => store.AddAsync(thread, Xunit.TestContext.Current.CancellationToken), Times.Once);
        }

        [Fact]
        public async Task AddCommentAsync_Should_Return_Response_Responsibility_To_Creator()
        {
            var context = new ReviewServiceTestContext(userId: 2);
            ReviewThread existing = ReviewServiceTestContext.CreateThread(responseRequiredFromUserId: 2);
            context.Store.Setup(store => store.GetAsync(existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
            context.Store.Setup(store => store.UpdateAsync(It.IsAny<ReviewThread>(), existing.Version, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            ReviewThread updated = await context.Service.AddCommentAsync(new AddReviewCommentRequest(existing.Id, "Checked.", existing.Version), Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(existing.CreatedByUserId, updated.ResponseRequiredFromUserId);
            Assert.Equal(2, updated.Version);
            Assert.Equal(2, updated.Comments.Count);
        }

        [Fact]
        public async Task ChangeStateAsync_Should_Reject_Stale_Version()
        {
            var context = new ReviewServiceTestContext();
            ReviewThread existing = ReviewServiceTestContext.CreateThread() with { Version = 3 };
            context.Store.Setup(store => store.GetAsync(existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
            await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.ChangeStateAsync(new ChangeReviewStateRequest(existing.Id, ReviewState.Resolved, 2), Xunit.TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task GetResponseRequiredForCurrentUserAsync_Should_Use_Persistent_User_Id()
        {
            var context = new ReviewServiceTestContext(userId: 42);
            context.Store.Setup(store => store.GetResponseRequiredForUserAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync([]);
            Assert.Empty(await context.Service.GetResponseRequiredForCurrentUserAsync(Xunit.TestContext.Current.CancellationToken));
            context.Store.Verify(store => store.GetResponseRequiredForUserAsync(42, Xunit.TestContext.Current.CancellationToken), Times.Once);
        }

        private sealed class ReviewServiceTestContext
        {
            internal static readonly ReviewSubjectReference Subject = new(ReviewSubjectType.Measurement, Guid.NewGuid(), "study", "series", "instance", 3);
            internal ReviewServiceTestContext(int userId = 1)
            {
                var userContext = new Mock<ICurrentUserContext>();
                userContext.Setup(value => value.GetCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new CurrentUser(userId, $"user{userId}", "Test", "User", $"TU{userId}", true));
                Store = new Mock<IReviewStore>(MockBehavior.Strict);
                Store.Setup(store => store.AddAsync(It.IsAny<ReviewThread>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
                Service = new ReviewService(userContext.Object, Store.Object);
            }
            internal ReviewService Service { get; }
            internal Mock<IReviewStore> Store { get; }
            internal static ReviewThread CreateThread(int? responseRequiredFromUserId = null)
            {
                Guid id = Guid.NewGuid();
                return new ReviewThread(id, Subject, "Measurement", ReviewState.Open, ReviewPriority.Normal, 1, DateTime.UtcNow, null, responseRequiredFromUserId, null, null, null, null, null, 1, [new ReviewComment(Guid.NewGuid(), id, 1, DateTime.UtcNow, "Question")]);
            }
        }
    }
}
