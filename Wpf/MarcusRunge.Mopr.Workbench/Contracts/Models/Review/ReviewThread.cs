using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using System;
using System.Collections.Generic;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    /// <summary>
    /// Represents a review thread, which contains comments and metadata related to a specific review subject.
    /// </summary>
    /// <seealso cref="ReviewData" />
    public sealed record ReviewThread : ReviewData
    {
        /// <summary>
        /// Gets or sets the ID of the user to whom the review thread is assigned.
        /// </summary>
        public int? AssignedToUserId { get; set; }

        /// <summary>
        /// Gets or sets the UTC date and time when the review thread was closed.
        /// </summary>
        public DateTime? ClosedAtUtc { get; set; }

        /// <summary>
        /// Gets or sets the ID of the user who closed the review thread.
        /// </summary>
        public int? ClosedByUserId { get; set; }

        /// <summary>
        /// Gets or sets the comments associated with the review thread.
        /// </summary>
        public IReadOnlyList<ReviewComment> Comments { get; set; } = [];

        /// <summary>
        /// Gets or sets the UTC date and time when the review thread was created.
        /// </summary>
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Gets or sets the ID of the user who created the review thread.
        /// </summary>
        public int CreatedByUserId { get; set; }

        /// <summary>Gets or sets the immutable audit events of the review.</summary>
        public IReadOnlyList<ReviewEvent> Events { get; set; } = [];

        /// <summary>Gets or sets the persistent participants of the review.</summary>
        public IReadOnlyList<ReviewParticipant> Participants { get; set; } = [];

        /// <summary>
        /// Gets or sets the priority of the review thread.
        /// </summary>
        public ReviewPriority Priority { get; set; }

        /// <summary>
        /// Gets or sets the UTC date and time when the review thread was resolved.
        /// </summary>
        public DateTime? ResolvedAtUtc { get; set; }

        /// <summary>
        /// Gets or sets the ID of the user who resolved the review thread.
        /// </summary>
        public int? ResolvedByUserId { get; set; }

        /// <summary>
        /// Gets or sets the UTC date and time when the response is due.
        /// </summary>
        public DateTime? ResponseDueAtUtc { get; set; }

        /// <summary>
        /// Gets or sets the ID of the user who is required to provide a response.
        /// </summary>
        public int? ResponseRequiredFromUserId { get; set; }

        /// <summary>
        /// Gets or sets the state of the review thread.
        /// </summary>
        public ReviewState State { get; set; }

        /// <summary>
        /// Gets or sets the review subject.
        /// </summary>
        public ReviewSubjectReference Subject { get; set; } = default!;

        /// <summary>
        /// Gets or sets the display text snapshot for the review subject.
        /// </summary>
        public string SubjectDisplayTextSnapshot { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the version of the review thread.
        /// </summary>
        public int Version { get; set; }
    }
}