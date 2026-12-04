using MarcusRunge.Mopr.Workbench.Services.Review.Models;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Contracts
{
    public interface IReviewStore
    {
        Task<ReviewThread?> GetAsync(Guid threadId, CancellationToken cancellationToken);

        Task<IReadOnlyList<ReviewThread>> GetForSubjectAsync(ReviewSubjectReference subject, CancellationToken cancellationToken);

        Task<IReadOnlyList<ReviewThread>> GetResponseRequiredForUserAsync(int userId, CancellationToken cancellationToken);

        Task AddAsync(ReviewThread thread, CancellationToken cancellationToken);

        Task UpdateAsync(ReviewThread thread, int expectedVersion, CancellationToken cancellationToken);
    }
}