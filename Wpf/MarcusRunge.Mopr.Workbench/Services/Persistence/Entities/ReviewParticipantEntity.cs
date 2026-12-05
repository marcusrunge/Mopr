using MarcusRunge.Mopr.Workbench.Contracts.Enums;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Entities
{
    public sealed class ReviewParticipantEntity
    {
        public DateTime AddedAtUtc { get; set; }
        public int AddedByUserId { get; set; }
        public Guid EntityId { get; set; }
        public int Id { get; set; }
        public bool IncludeInMyReviews { get; set; }
        public ReviewParticipantRole Role { get; set; }
        public int ReviewThreadId { get; set; }
        public ReviewThreadEntity ReviewThread { get; set; } = null!;
        public int UserId { get; set; }
    }
}
