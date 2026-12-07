using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;

namespace MarcusRunge.Mopr.Workbench.Modules.Review.Contracts
{
    public interface IReviewSubjectNavigationService
    {
        Task<ReviewSubjectNavigationResult> NavigateAsync(ReviewSubjectReference subject, CancellationToken cancellationToken);
    }

    public sealed record ReviewSubjectNavigationResult(bool IsSuccessful, string UserMessage, string TechnicalDetails = "")
    {
        public static ReviewSubjectNavigationResult Success() => new(true, string.Empty);
        public static ReviewSubjectNavigationResult Failure(string userMessage, string technicalDetails = "") => new(false, userMessage, technicalDetails);
    }
}
