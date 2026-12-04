using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Configurations
{
    internal sealed class ReviewCommentConfiguration : IEntityTypeConfiguration<ReviewCommentEntity>
    {
        public void Configure(EntityTypeBuilder<ReviewCommentEntity> builder)
        {
            builder.ToTable("ReviewComments");
            builder.HasKey(value => value.Id);
            builder.HasIndex(value => value.EntityId).IsUnique();
            builder.Property(value => value.Text).HasMaxLength(4000).IsRequired();
            builder.HasOne(value => value.ReviewThread).WithMany(value => value.Comments).HasForeignKey(value => value.ReviewThreadId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<User>().WithMany().HasForeignKey(value => value.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
