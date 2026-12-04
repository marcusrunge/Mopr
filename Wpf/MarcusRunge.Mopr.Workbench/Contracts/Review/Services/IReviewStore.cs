using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MarcusRunge.Mopr.Workbench.Contracts.Review.Models;

namespace MarcusRunge.Mopr.Workbench.Contracts.Review.Services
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
