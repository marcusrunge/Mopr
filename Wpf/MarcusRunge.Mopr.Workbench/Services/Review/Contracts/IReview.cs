namespace MarcusRunge.Mopr.Workbench.Services.Review.Contracts
{
    public interface IReview
    {
        /// <summary>
        /// Occurs when an exception is thrown.
        /// </summary>
        event Action<Exception> ExceptionThrown;

        /// <summary>
        /// Gets the review service.
        /// </summary> 
        IReviewService? ReviewService { get; }
    }
}