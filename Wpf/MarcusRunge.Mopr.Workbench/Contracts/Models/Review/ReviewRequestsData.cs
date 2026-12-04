using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    /// <summary>
    /// Represents the base class for all review requests.
    /// </summary>
    /// <seealso cref="ReviewData"/>
    public abstract record ReviewRequestsData : ReviewData
    {
        /// <summary>
        /// Gets or sets the expected version of the review.
        /// </summary>
        public int ExpectedVersion { get; set; }

        /// <summary>
        /// Gets or sets the ID of the thread to which the review belongs.
        /// </summary>
        public Guid ThreadId { get; set; }
    }
}