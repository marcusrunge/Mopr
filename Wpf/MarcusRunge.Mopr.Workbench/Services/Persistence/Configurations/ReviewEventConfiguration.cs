using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Configurations
{
    internal sealed class ReviewEventConfiguration : IEntityTypeConfiguration<ReviewEventEntity>
    {
        public void Configure(EntityTypeBuilder<ReviewEventEntity> builder)
        {
            builder.ToTable("ReviewEvents");
            builder.HasKey(value => value.Id);
            builder.HasIndex(value => value.EntityId).IsUnique();
            builder.Property(value => value.EventType).HasMaxLength(64).IsRequired();
            builder.Property(value => value.DataJson).HasMaxLength(4000);
            builder.HasOne(value => value.ReviewThread).WithMany(value => value.Events).HasForeignKey(value => value.ReviewThreadId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<User>().WithMany().HasForeignKey(value => value.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
