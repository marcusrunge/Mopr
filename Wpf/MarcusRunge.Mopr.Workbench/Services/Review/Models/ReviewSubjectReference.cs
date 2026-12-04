using MarcusRunge.Mopr.Workbench.Services.Review.Enums;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Models
{
    public sealed record ReviewSubjectReference(ReviewSubjectType SubjectType, Guid SubjectEntityId, string StudyInstanceUid, string SeriesInstanceUid, string SopInstanceUid, int FrameIndex)
    {
        public ReviewSubjectReference Validate()
        {
            if (SubjectEntityId == Guid.Empty) throw new ArgumentException("The review subject entity ID must not be empty.", nameof(SubjectEntityId));
            ArgumentException.ThrowIfNullOrWhiteSpace(StudyInstanceUid);
            ArgumentException.ThrowIfNullOrWhiteSpace(SeriesInstanceUid);
            ArgumentException.ThrowIfNullOrWhiteSpace(SopInstanceUid);
            if (FrameIndex < 0) throw new ArgumentOutOfRangeException(nameof(FrameIndex));
            return this;
        }
    }
}
