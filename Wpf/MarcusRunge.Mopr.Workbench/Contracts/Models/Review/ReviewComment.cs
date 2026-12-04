using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    /// <summary>
    /// Represents a comment in the review process.
    /// </summary>
    /// <seealso cref="ReviewData"/>
    public sealed record ReviewComment : ReviewData
    {
        /// <summary>
        /// Gets or sets the user ID of the author.
        /// </summary>
        public int AuthorUserId { get; set; }

        /// <summary>
        /// Gets or sets the date and time when the comment was created (in UTC).
        /// </summary>
        public DateTime CreatedAtUtc { get; set; }

        /// <summary>
        /// Gets or sets the text of the comment.
        /// </summary>
        public string Text { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the unique identifier of the thread to which the comment belongs.
        /// </summary>
        public Guid ThreadId { get; set; }
    }
}