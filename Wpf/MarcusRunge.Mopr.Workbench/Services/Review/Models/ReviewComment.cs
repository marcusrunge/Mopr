namespace MarcusRunge.Mopr.Workbench.Services.Review.Models
{
    public sealed record ReviewComment(Guid Id, Guid ThreadId, int AuthorUserId, DateTime CreatedAtUtc, string Text);
}
