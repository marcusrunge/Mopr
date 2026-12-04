using MarcusRunge.Mopr.Workbench.Services.Review.Enums;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Models
{
    public sealed record ReviewThread(Guid Id, ReviewSubjectReference Subject, string SubjectDisplayTextSnapshot, ReviewState State, ReviewPriority Priority, int CreatedByUserId, DateTime CreatedAtUtc, int? AssignedToUserId, int? ResponseRequiredFromUserId, DateTime? ResponseDueAtUtc, int? ResolvedByUserId, DateTime? ResolvedAtUtc, int? ClosedByUserId, DateTime? ClosedAtUtc, int Version, IReadOnlyList<ReviewComment> Comments);
}
