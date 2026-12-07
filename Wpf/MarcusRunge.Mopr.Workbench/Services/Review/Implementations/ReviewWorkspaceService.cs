using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Implementations
{
    internal sealed class ReviewWorkspaceService : CreateableBindableBase<IReviewWorkspaceService, ReviewWorkspaceService, IReviewBase>, IReviewWorkspaceService
    {
        private static readonly TimeSpan RecentlyClosedWindow = TimeSpan.FromDays(30);
        private IReviewBase? _base;
        private IReviewBase Base => _base ?? throw new InvalidOperationException("The review workspace service has not been initialized.");
        private ICurrentUserContext CurrentUserContext => Base.Application.IdentityService?.CurrentUserContext ?? throw new InvalidOperationException("The current-user context has not been initialized.");
        private IReviewRepository ReviewRepository => Base.Persistence.Review ?? throw new InvalidOperationException("The review repository has not been initialized.");

        public async Task<ReviewWorkspace> LoadForCurrentUserAsync(CancellationToken cancellationToken)
        {
            var user = await CurrentUserContext.GetCurrentUserAsync(cancellationToken);
            if (user is null || !user.IsActive) throw new InvalidOperationException("An active persistent MOPR user is required to load the review workspace.");
            DateTime nowUtc = DateTime.UtcNow;
            IReadOnlyList<ReviewThread> threads = await ReviewRepository.GetWorkspaceForUserAsync(user.Id, nowUtc.Subtract(RecentlyClosedWindow), cancellationToken);
            return new ReviewWorkspace
            {
                All = [.. threads.GroupBy(value => value.Id).Select(value => value.First()).OrderBy(value => value.State == ReviewState.Closed).ThenByDescending(value => value.Priority).ThenByDescending(value => value.CreatedAtUtc)],
                MyReviews = [.. threads.Where(value => value.State is ReviewState.Open or ReviewState.InProgress && (value.CreatedByUserId == user.Id || value.AssignedToUserId == user.Id || value.ResponseRequiredFromUserId == user.Id || value.Participants.Any(participant => participant.UserId == user.Id && participant.IncludeInMyReviews))).GroupBy(value => value.Id).Select(value => value.First()).OrderByDescending(value => value.Priority).ThenBy(value => value.ResponseDueAtUtc == null).ThenBy(value => value.ResponseDueAtUtc).ThenByDescending(value => value.CreatedAtUtc)],
                ResponseRequiredFromMe = [.. threads.Where(value => value.ResponseRequiredFromUserId == user.Id && value.State != ReviewState.Closed).OrderBy(value => value.ResponseDueAtUtc == null).ThenBy(value => value.ResponseDueAtUtc).ThenByDescending(value => value.Priority)],
                AssignedToMe = [.. threads.Where(value => value.AssignedToUserId == user.Id && value.State != ReviewState.Closed).OrderByDescending(value => value.Priority).ThenBy(value => value.ResponseDueAtUtc)],
                CreatedByMe = [.. threads.Where(value => value.CreatedByUserId == user.Id && value.State != ReviewState.Closed).OrderByDescending(value => value.CreatedAtUtc)],
                OverdueResponses = [.. threads.Where(value => value.ResponseRequiredFromUserId == user.Id && value.State != ReviewState.Closed && value.ResponseDueAtUtc < nowUtc).OrderBy(value => value.ResponseDueAtUtc)],
                RecentlyClosed = [.. threads.Where(value => value.State == ReviewState.Closed && value.ClosedAtUtc >= nowUtc.Subtract(RecentlyClosedWindow)).OrderByDescending(value => value.ClosedAtUtc)]
            };
        }
        protected override void OnCreate(IReviewBase @base) => _base = @base ?? throw new ArgumentNullException(nameof(@base));

        protected override Task OnCreateAsync(IReviewBase @base, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
