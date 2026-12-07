using MarcusRunge.Mopr.Workbench.Contracts.Enums;

namespace MarcusRunge.Mopr.Workbench.Modules.Review.Models
{
    public sealed record ReviewTimelineItem(Guid Id, ReviewEventType EventType, string Title, string Description, string ActorDisplayName, string OccurredAtDisplayText, Guid? RelatedEntityId, DateTime OccurredAtUtc)
    {
        public bool IsComment => EventType == ReviewEventType.CommentAdded;
    }
}
