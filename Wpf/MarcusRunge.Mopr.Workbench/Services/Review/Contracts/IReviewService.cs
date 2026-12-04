using MarcusRunge.Mopr.Workbench.Services.Review.Models;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Contracts
{
    public interface IReviewService
    {
        Task<ReviewThread> CreateThreadAsync(CreateReviewThreadRequest request, CancellationToken cancellationToken);
        Task<ReviewThread> AddCommentAsync(AddReviewCommentRequest request, CancellationToken cancellationToken);
        Task<ReviewThread> RequestResponseAsync(RequestReviewResponseRequest request, CancellationToken cancellationToken);
        Task<ReviewThread> AssignAsync(AssignReviewRequest request, CancellationToken cancellationToken);
        Task<ReviewThread> ChangeStateAsync(ChangeReviewStateRequest request, CancellationToken cancellationToken);
        Task<ReviewThread?> GetThreadAsync(Guid threadId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ReviewThread>> GetThreadsForSubjectAsync(ReviewSubjectReference subject, CancellationToken cancellationToken);
        Task<IReadOnlyList<ReviewThread>> GetResponseRequiredForCurrentUserAsync(CancellationToken cancellationToken);
    }
}
