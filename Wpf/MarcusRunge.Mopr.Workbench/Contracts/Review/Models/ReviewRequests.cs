using System;
using MarcusRunge.Mopr.Workbench.Contracts.Review.Enums;

namespace MarcusRunge.Mopr.Workbench.Contracts.Review.Models
{
    public sealed record CreateReviewThreadRequest(ReviewSubjectReference Subject, string SubjectDisplayTextSnapshot, string InitialComment, ReviewPriority Priority = ReviewPriority.Normal, int? AssignedToUserId = null, int? ResponseRequiredFromUserId = null, DateTime? ResponseDueAtUtc = null);
    public sealed record AddReviewCommentRequest(Guid ThreadId, string Text, int ExpectedVersion);
    public sealed record RequestReviewResponseRequest(Guid ThreadId, int RequestedUserId, DateTime? ResponseDueAtUtc, int ExpectedVersion);
    public sealed record ChangeReviewStateRequest(Guid ThreadId, ReviewState NewState, int ExpectedVersion);
    public sealed record AssignReviewRequest(Guid ThreadId, int? AssignedToUserId, int ExpectedVersion);
}
