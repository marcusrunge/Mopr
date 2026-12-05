using MarcusRunge.Mopr.Workbench.Contracts.Enums;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Entities
{
    public sealed class ReviewThreadEntity
    {
        public int Id { get; set; }
        public Guid EntityId { get; set; }
        public ReviewSubjectType SubjectType { get; set; }
        public Guid SubjectEntityId { get; set; }
        public string StudyInstanceUid { get; set; } = string.Empty;
        public string SeriesInstanceUid { get; set; } = string.Empty;
        public string SopInstanceUid { get; set; } = string.Empty;
        public int FrameIndex { get; set; }
        public string SubjectDisplayTextSnapshot { get; set; } = string.Empty;
        public ReviewState State { get; set; }
        public ReviewPriority Priority { get; set; }
        public int CreatedByUserId { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public int? AssignedToUserId { get; set; }
        public int? ResponseRequiredFromUserId { get; set; }
        public DateTime? ResponseDueAtUtc { get; set; }
        public int? ResolvedByUserId { get; set; }
        public DateTime? ResolvedAtUtc { get; set; }
        public int? ClosedByUserId { get; set; }
        public DateTime? ClosedAtUtc { get; set; }
        public int Version { get; set; }
        public ICollection<ReviewCommentEntity> Comments { get; set; } = [];
        public ICollection<ReviewEventEntity> Events { get; set; } = [];
        public ICollection<ReviewParticipantEntity> Participants { get; set; } = [];
    }
}
