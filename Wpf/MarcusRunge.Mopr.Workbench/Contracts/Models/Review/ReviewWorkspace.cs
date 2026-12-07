using System.Collections.Generic;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    /// <summary>Contains the personal review work queues for one persistent MOPR user.</summary>
    public sealed record ReviewWorkspace
    {
        /// <summary>Gets or sets all review threads relevant to the current user.</summary>
        public IReadOnlyList<ReviewThread> All { get; set; } = [];

        /// <summary>Gets or sets active reviews that belong to the current user's personal review worklist.</summary>
        public IReadOnlyList<ReviewThread> MyReviews { get; set; } = [];

        /// <summary>Gets or sets reviews assigned to the current user.</summary>
        public IReadOnlyList<ReviewThread> AssignedToMe { get; set; } = [];

        /// <summary>Gets or sets reviews created by the current user.</summary>
        public IReadOnlyList<ReviewThread> CreatedByMe { get; set; } = [];

        /// <summary>Gets or sets reviews with an overdue response requirement for the current user.</summary>
        public IReadOnlyList<ReviewThread> OverdueResponses { get; set; } = [];

        /// <summary>Gets or sets reviews that currently require a response from the current user.</summary>
        public IReadOnlyList<ReviewThread> ResponseRequiredFromMe { get; set; } = [];

        /// <summary>Gets or sets reviews closed recently by or for the current user.</summary>
        public IReadOnlyList<ReviewThread> RecentlyClosed { get; set; } = [];
    }
}
