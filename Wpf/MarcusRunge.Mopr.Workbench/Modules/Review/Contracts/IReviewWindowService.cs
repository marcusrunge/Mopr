namespace MarcusRunge.Mopr.Workbench.Modules.Review.Contracts
{
    /// <summary>Controls the single modeless review tool window.</summary>
    public interface IReviewWindowService
    {
        /// <summary>Shows or activates the review tool window and optionally selects one thread.</summary>
        void Show(Guid? reviewThreadId = null);

        /// <summary>Closes the review window and activates the imaging main window.</summary>
        void CloseAndActivateImaging();
    }
}
