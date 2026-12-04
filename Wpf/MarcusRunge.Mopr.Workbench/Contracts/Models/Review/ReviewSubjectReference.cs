using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    /// <summary>
    /// Represents a reference to the subject of a review.
    /// </summary>
    public sealed record ReviewSubjectReference
    {
        /// <summary>
        /// Gets or sets the index of the frame.
        /// </summary>
        public int FrameIndex { get; set; }

        /// <summary>
        /// Gets or sets the UID of the series instance.
        /// </summary>
        public string SeriesInstanceUid { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the UID of the SOP instance.
        /// </summary>
        public string SopInstanceUid { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the UID of the study instance.
        /// </summary>
        public string StudyInstanceUid { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the ID of the subject entity.
        /// </summary>
        public Guid SubjectEntityId { get; set; }

        /// <summary>
        /// Gets or sets the type of the subject.
        /// </summary>
        public ReviewSubjectType SubjectType { get; set; }

        /// <summary>
        /// Validates the review subject reference.
        /// </summary>
        /// <returns>The validated review subject reference.</returns>
        public ReviewSubjectReference Validate()
        {
            if (SubjectEntityId == Guid.Empty) throw new ArgumentException("The review subject entity ID must not be empty.", nameof(SubjectEntityId));
            if (string.IsNullOrWhiteSpace(StudyInstanceUid)) throw new ArgumentException("The study instance UID must not be empty.", nameof(StudyInstanceUid));
            if (string.IsNullOrWhiteSpace(SeriesInstanceUid)) throw new ArgumentException("The series instance UID must not be empty.", nameof(SeriesInstanceUid));
            if (string.IsNullOrWhiteSpace(SopInstanceUid)) throw new ArgumentException("The SOP instance UID must not be empty.", nameof(SopInstanceUid));
            if (FrameIndex < 0) throw new ArgumentOutOfRangeException(nameof(FrameIndex));
            return this;
        }
    }
}