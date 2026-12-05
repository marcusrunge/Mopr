using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    /// <summary>
    /// Represents a request to add a comment to a review.
    /// </summary>
    /// <seealso cref="ReviewRequestsData"/>
    public sealed record AddReviewCommentRequest : ReviewRequestsData
    {
        /// <summary>
        /// Gets or sets the text of the comment.
        /// </summary>
        public string Text { get; set; } = string.Empty;
    }

    /// <summary>
    /// Represents a request to assign a review to a user.
    /// </summary>
    /// <seealso cref="ReviewRequestsData"/>
    public sealed record AssignReviewRequest : ReviewRequestsData
    {
        /// <summary>
        /// Gets or sets the user ID of the user to whom the review is assigned.
        /// </summary>
        public int? AssignedToUserId { get; set; }
    }

    /// <summary>
    /// Represents a request to change the state of a review.
    /// </summary>
    /// <seealso cref="ReviewRequestsData"/>
    public sealed record ChangeReviewStateRequest : ReviewRequestsData
    {
        /// <summary>
        /// Gets or sets the new state of the review.
        /// </summary>
        public ReviewState NewState { get; set; }
    }

    /// <summary>
    /// Represents a request to create a new review thread.
    /// </summary>
    /// <seealso cref="ReviewData"/>
    public sealed record CreateReviewThreadRequest : ReviewData
    {
        /// <summary>
        /// Gets or sets the user ID of the user to whom the review thread is assigned.
        /// </summary>
        public int? AssignedToUserId { get; set; }

        /// <summary>
        /// Gets or sets the initial comment for the review thread.
        /// </summary>
        public string InitialComment { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the priority of the review thread.
        /// </summary>
        public ReviewPriority Priority { get; set; } = ReviewPriority.Normal;

        /// <summary>
        /// Gets or sets the UTC date and time when a response is due.
        /// </summary>
        public DateTime? ResponseDueAtUtc { get; set; }

        /// <summary>
        /// Gets or sets the user ID of the user who is required to provide a response.
        /// </summary>
        public int? ResponseRequiredFromUserId { get; set; }

        /// <summary>
        /// Gets or sets the subject of the review thread.
        /// </summary>
        public ReviewSubjectReference Subject { get; set; } = new();

        /// <summary>
        /// Gets or sets the display text snapshot of the subject.
        /// </summary>
        public string SubjectDisplayTextSnapshot { get; set; } = string.Empty;
    }

    /// <summary>
    /// Represents a request to request a review response.
    /// </summary>
    /// <seealso cref="ReviewRequestsData"/>
    public sealed record RequestReviewResponseRequest : ReviewRequestsData
    {
        /// <summary>
        /// Gets or sets the user ID of the user who requested the review response.
        /// </summary>
        public int RequestedUserId { get; set; }

        /// <summary>
        /// Gets or sets the UTC date and time when a response is due.
        /// </summary>
        public DateTime? ResponseDueAtUtc { get; set; }
    }
    /// <summary>
    /// Represents a request to set the following status for a review.
    /// </summary>
    /// <seealso cref="ReviewRequestsData" />
    /// <seealso cref="IEquatable&lt;ReviewData&gt;" />
    /// <seealso cref="IEquatable&lt;ReviewRequestsData&gt;" />
    /// <seealso cref="IEquatable&lt;SetReviewFollowingRequest&gt;" />
    public sealed record SetReviewFollowingRequest : ReviewRequestsData
    {
        /// <summary>
        /// Gets or sets a value indicating whether the review should be included in the user's reviews.
        /// </summary>
        public bool IncludeInMyReviews { get; set; }
    }
}