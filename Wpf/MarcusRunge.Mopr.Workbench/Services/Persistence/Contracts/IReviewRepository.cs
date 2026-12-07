using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts
{
    /// <summary>
    /// Defines the interface for a review repository.
    /// </summary>
    public interface IReviewRepository
    {
        /// <summary>
        /// Adds a review thread to the repository.
        /// </summary>
        /// <param name="thread">The review thread to add.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task AddAsync(ReviewThread thread, CancellationToken cancellationToken);

        /// <summary>
        /// Gets a review thread by its ID.
        /// </summary>
        /// <param name="threadId">The ID of the review thread to get.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task<ReviewThread?> GetAsync(Guid threadId, CancellationToken cancellationToken);

        /// <summary>Gets the ordered audit events for one review thread.</summary>
        Task<IReadOnlyList<ReviewEvent>> GetEventsAsync(Guid threadId, CancellationToken cancellationToken);

        /// <summary>
        /// Gets review threads for a specific subject.
        /// </summary>
        /// <param name="subject">The subject for which to get review threads.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task<IReadOnlyList<ReviewThread>> GetForSubjectAsync(ReviewSubjectReference subject, CancellationToken cancellationToken);

        /// <summary>
        /// Gets review threads that require a response for a specific user.
        /// </summary>
        /// <param name="userId">The ID of the user for which to get review threads.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task<IReadOnlyList<ReviewThread>> GetResponseRequiredForUserAsync(int userId, CancellationToken cancellationToken);

        /// <summary>Gets all review threads relevant to the personal workspace of one persistent user.</summary>
        Task<IReadOnlyList<ReviewThread>> GetWorkspaceForUserAsync(int userId, DateTime recentlyClosedSinceUtc, CancellationToken cancellationToken);

        /// <summary>
        /// Updates a review thread in the repository.
        /// </summary>
        /// <param name="thread">The review thread to update.</param>
        /// <param name="expectedVersion">The expected version of the review thread.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        Task UpdateAsync(ReviewThread thread, int expectedVersion, CancellationToken cancellationToken);

        /// <summary>Updates a review thread and persists explicit domain audit events atomically.</summary>
        Task UpdateAsync(ReviewThread thread, int expectedVersion, IReadOnlyList<ReviewEvent> auditEvents, CancellationToken cancellationToken);
    }
}