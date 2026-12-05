using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Identity;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Review.Implementations;
using Moq;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Test
{
    public sealed class ReviewWorkspaceServiceTests
    {
        [Fact]
        public async Task LoadForCurrentUserAsync_Should_Produce_Distinct_Personal_Queues()
        {
            var userContext = new Mock<ICurrentUserContext>();
            userContext.Setup(value => value.GetCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new CurrentUser(7, "user7", "Test", "User", "TU7", true));
            DateTime now = DateTime.UtcNow;
            ReviewThread responseRequired = CreateThread(responseUserId: 7, dueAtUtc: now.AddHours(2));
            ReviewThread overdue = CreateThread(responseUserId: 7, dueAtUtc: now.AddHours(-2));
            ReviewThread assigned = CreateThread(assignedUserId: 7);
            ReviewThread created = CreateThread(createdByUserId: 7);
            ReviewThread closed = CreateThread(createdByUserId: 7, state: ReviewState.Closed, closedAtUtc: now.AddDays(-1));
            var repository = new Mock<IReviewRepository>();
            repository.Setup(value => value.GetWorkspaceForUserAsync(7, It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync([responseRequired, overdue, assigned, created, closed]);
            IReviewWorkspaceService service = CreateService(userContext.Object, repository.Object);

            ReviewWorkspace workspace = await service.LoadForCurrentUserAsync(Xunit.TestContext.Current.CancellationToken);

            Assert.Equal(5, workspace.All.Count);
            Assert.Equal(2, workspace.ResponseRequiredFromMe.Count);
            Assert.Equal(overdue.Id, Assert.Single(workspace.OverdueResponses).Id);
            Assert.Equal(assigned.Id, Assert.Single(workspace.AssignedToMe).Id);
            Assert.Equal(created.Id, Assert.Single(workspace.CreatedByMe).Id);
            Assert.Equal(closed.Id, Assert.Single(workspace.RecentlyClosed).Id);
        }

        [Fact]
        public async Task LoadForCurrentUserAsync_Should_Reject_Inactive_User()
        {
            var userContext = new Mock<ICurrentUserContext>();
            userContext.Setup(value => value.GetCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new CurrentUser(7, "user7", "Test", "User", "TU7", false));
            IReviewWorkspaceService service = CreateService(userContext.Object, Mock.Of<IReviewRepository>());

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.LoadForCurrentUserAsync(Xunit.TestContext.Current.CancellationToken));
        }

        private static IReviewWorkspaceService CreateService(ICurrentUserContext currentUserContext, IReviewRepository repository)
        {
            var identityService = new Mock<IIdentityService>();
            identityService.SetupGet(value => value.CurrentUserContext).Returns(currentUserContext);
            var application = new Mock<IApplication>();
            application.SetupGet(value => value.IdentityService).Returns(identityService.Object);
            var persistence = new Mock<IPersistence>();
            persistence.SetupGet(value => value.Review).Returns(repository);
            var reviewBase = new Mock<IReviewBase>();
            reviewBase.SetupGet(value => value.Application).Returns(application.Object);
            reviewBase.SetupGet(value => value.Persistence).Returns(persistence.Object);
            return ReviewWorkspaceService.Create(reviewBase.Object, CreationLifetime.Scoped) ?? throw new InvalidOperationException("The review workspace service could not be created for the test.");
        }

        private static ReviewThread CreateThread(int createdByUserId = 1, int? assignedUserId = null, int? responseUserId = null, DateTime? dueAtUtc = null, ReviewState state = ReviewState.Open, DateTime? closedAtUtc = null) => new() { Id = Guid.NewGuid(), SubjectDisplayTextSnapshot = "Measurement", CreatedByUserId = createdByUserId, AssignedToUserId = assignedUserId, ResponseRequiredFromUserId = responseUserId, ResponseDueAtUtc = dueAtUtc, State = state, ClosedAtUtc = closedAtUtc, Priority = ReviewPriority.Normal, Version = 1 };
    }
}
