using MarcusRunge.Mopr.Workbench.Contracts.Review.Enums;
using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Review.Models
{
    public sealed record ReviewSubjectReference(ReviewSubjectType SubjectType, Guid SubjectEntityId, string StudyInstanceUid, string SeriesInstanceUid, string SopInstanceUid, int FrameIndex)
    {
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
