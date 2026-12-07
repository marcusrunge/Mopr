using MarcusRunge.Mopr.Workbench.Contracts.Enums;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Review
{
    public sealed record ReviewEvent
    {
        public Guid Id { get; init; }
        public ReviewEventType EventType { get; init; }
        public int ActorUserId { get; init; }
        public int? AffectedUserId { get; init; }
        public DateTime OccurredAtUtc { get; init; }
        public Guid? RelatedEntityId { get; init; }
        public string? PreviousValue { get; init; }
        public string? NewValue { get; init; }
        public int ThreadVersion { get; init; }
    }
}
