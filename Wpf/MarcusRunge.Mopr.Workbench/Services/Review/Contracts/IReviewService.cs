using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Contracts
{
    /// <summary>
    /// Provides methods for managing review operations.
    /// </summary>
    public interface IReviewService
    {
        event Action? ReviewChanged;
        /// <summary>
        /// Adds a comment to a review thread.
        /// </summary>
        /// <param name="request">The request containing the comment details.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The updated review thread.</returns>
        Task<ReviewThread> AddCommentAsync(AddReviewCommentRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Assigns a review thread to a user.
        /// </summary>
        /// <param name="request">The request containing the assignment details.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The updated review thread.</returns>
        Task<ReviewThread> AssignAsync(AssignReviewRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Changes the state of a review thread.
        /// </summary>
        /// <param name="request">The request containing the state change details.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The updated review thread.</returns>
        Task<ReviewThread> ChangeStateAsync(ChangeReviewStateRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Creates a new review thread.
        /// </summary>
        /// <param name="request">The request containing the thread details.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The created review thread.</returns>
        Task<ReviewThread> CreateThreadAsync(CreateReviewThreadRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Gets the review threads for which a response is required from the current user.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The list of review threads.</returns>
        Task<IReadOnlyList<ReviewThread>> GetResponseRequiredForCurrentUserAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Gets a review thread by its ID.
        /// </summary>
        /// <param name="threadId">The ID of the review thread.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The review thread, or null if not found.</returns>
        Task<ReviewThread?> GetThreadAsync(Guid threadId, CancellationToken cancellationToken);

        /// <summary>
        /// Gets the review threads for a specific subject.
        /// </summary>
        /// <param name="subject">The subject for which to get review threads.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The list of review threads.</returns>
        Task<IReadOnlyList<ReviewThread>> GetThreadsForSubjectAsync(ReviewSubjectReference subject, CancellationToken cancellationToken);

        /// <summary>
        /// Requests a response for a review thread.
        /// </summary>
        /// <param name="request">The request containing the response details.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The updated review thread.</returns>
        Task<ReviewThread> RequestResponseAsync(RequestReviewResponseRequest request, CancellationToken cancellationToken);
        Task<IReadOnlyList<ReviewUserOption>> GetActiveUsersAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<ReviewEvent>> GetEventsAsync(Guid threadId, CancellationToken cancellationToken);
        Task<int> GetCurrentUserIdAsync(CancellationToken cancellationToken);
        Task<ReviewThread> SetFollowingAsync(SetReviewFollowingRequest request, CancellationToken cancellationToken);
    }
}