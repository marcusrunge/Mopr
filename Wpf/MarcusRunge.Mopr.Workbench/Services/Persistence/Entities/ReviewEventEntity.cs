namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Entities
{
    public sealed class ReviewEventEntity
    {
        public int Id { get; set; }
        public Guid EntityId { get; set; }
        public int ReviewThreadId { get; set; }
        public int ActorUserId { get; set; }
        public DateTime OccurredAtUtc { get; set; }
        public string EventType { get; set; } = string.Empty;
        public string? DataJson { get; set; }
        public ReviewThreadEntity ReviewThread { get; set; } = null!;
    }
}
