namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Entities
{
    public sealed class ReviewCommentEntity
    {
        public int Id { get; set; }
        public Guid EntityId { get; set; }
        public int ReviewThreadId { get; set; }
        public int AuthorUserId { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public string Text { get; set; } = string.Empty;
        public ReviewThreadEntity ReviewThread { get; set; } = null!;
    }
}
