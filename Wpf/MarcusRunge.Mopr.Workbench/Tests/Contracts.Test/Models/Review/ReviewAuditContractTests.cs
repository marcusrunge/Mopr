using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Contracts.Test.Models.Review
{
    public sealed class ReviewAuditContractTests
    {
        [Fact]
        public void ReviewThread_Should_Expose_Empty_Immutable_Audit_History_By_Default()
        {
            var thread = new ReviewThread();
            Assert.Empty(thread.Events);
        }

        [Fact]
        public void ReviewEvent_Should_Preserve_Timeline_Link_And_Change_Values()
        {
            Guid relatedEntityId = Guid.NewGuid();
            var value = new ReviewEvent { Id = Guid.NewGuid(), EventType = ReviewEventType.CommentAdded, ActorUserId = 7, AffectedUserId = 8, OccurredAtUtc = DateTime.UtcNow, RelatedEntityId = relatedEntityId, PreviousValue = "Open", NewValue = "Resolved", ThreadVersion = 4 };
            Assert.Equal(ReviewEventType.CommentAdded, value.EventType);
            Assert.Equal(relatedEntityId, value.RelatedEntityId);
            Assert.Equal("Open", value.PreviousValue);
            Assert.Equal("Resolved", value.NewValue);
            Assert.Equal(4, value.ThreadVersion);
        }
    }
}
