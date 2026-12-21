using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Configurations
{
    internal sealed class ReviewThreadConfiguration : IEntityTypeConfiguration<ReviewThreadEntity>
    {
        public void Configure(EntityTypeBuilder<ReviewThreadEntity> builder)
        {
            builder.ToTable("ReviewThreads");
            builder.HasKey(value => value.Id);
            builder.HasIndex(value => value.EntityId).IsUnique();
            builder.HasOne<Measurement>().WithMany().HasForeignKey(value => value.SubjectEntityId).HasPrincipalKey(value => value.EntityId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(value => new { value.SubjectType, value.SubjectEntityId, value.StudyInstanceUid, value.SeriesInstanceUid, value.SopInstanceUid, value.FrameIndex });
            builder.HasIndex(value => new { value.ResponseRequiredFromUserId, value.State });
            builder.Property(value => value.StudyInstanceUid).HasMaxLength(128).IsRequired();
            builder.Property(value => value.SeriesInstanceUid).HasMaxLength(128).IsRequired();
            builder.Property(value => value.SopInstanceUid).HasMaxLength(128).IsRequired();
            builder.Property(value => value.SubjectDisplayTextSnapshot).HasMaxLength(500).IsRequired();
            builder.Property(value => value.Version).IsConcurrencyToken();
            builder.HasOne<User>().WithMany().HasForeignKey(value => value.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>().WithMany().HasForeignKey(value => value.AssignedToUserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>().WithMany().HasForeignKey(value => value.ResponseRequiredFromUserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>().WithMany().HasForeignKey(value => value.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>().WithMany().HasForeignKey(value => value.ClosedByUserId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
