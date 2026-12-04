using System;
namespace MarcusRunge.Mopr.Workbench.Contracts.Review.Models
{
    public sealed record ReviewComment(Guid Id, Guid ThreadId, int AuthorUserId, DateTime CreatedAtUtc, string Text);
}
