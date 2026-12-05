using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Configurations
{
    internal sealed class ReviewParticipantConfiguration : IEntityTypeConfiguration<ReviewParticipantEntity>
    {
        public void Configure(EntityTypeBuilder<ReviewParticipantEntity> builder)
        {
            builder.ToTable("ReviewParticipants");
            builder.HasKey(value => value.Id);
            builder.HasIndex(value => value.EntityId).IsUnique();
            builder.HasIndex(value => new { value.ReviewThreadId, value.UserId }).IsUnique();
            builder.HasIndex(value => new { value.UserId, value.IncludeInMyReviews });
            builder.HasOne(value => value.ReviewThread).WithMany(value => value.Participants).HasForeignKey(value => value.ReviewThreadId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<User>().WithMany().HasForeignKey(value => value.UserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>().WithMany().HasForeignKey(value => value.AddedByUserId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
