using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Contracts
{
    /// <summary>Loads aggregated personal review work queues without exposing review commands.</summary>
    public interface IReviewWorkspaceService
    {
        /// <summary>Loads the personal review workspace for the current persistent MOPR user.</summary>
        Task<ReviewWorkspace> LoadForCurrentUserAsync(CancellationToken cancellationToken);
    }
}
