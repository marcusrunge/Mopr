using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    /// <summary>
    /// Represents the base class for all review-related data.
    /// </summary>
    public abstract class ReviewData
    {
        /// <summary>
        /// Gets or sets the ID of the review data.
        /// </summary>
        public Guid Id { get; set; } = Guid.Empty;
    }
}