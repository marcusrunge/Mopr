using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Contexts
{
    internal sealed class PersistenceDbContext(DbContextOptions<PersistenceDbContext> options) : DbContext(options)
    {
        private IDisposable? _operationLease;

        /// <summary>Associates the context lifetime with one aggregate Persistence operation.</summary>
        internal void AttachOperationLease(IDisposable lease)
        {
            ArgumentNullException.ThrowIfNull(lease);
            if (Interlocked.CompareExchange(ref _operationLease, lease, null) is not null) throw new InvalidOperationException("The context is already tracked.");
        }

        public override void Dispose()
        {
            try { base.Dispose(); }
            finally { Interlocked.Exchange(ref _operationLease, null)?.Dispose(); }
        }

        public override async ValueTask DisposeAsync()
        {
            try { await base.DisposeAsync().ConfigureAwait(false); }
            finally { Interlocked.Exchange(ref _operationLease, null)?.Dispose(); }
        }

        internal DbSet<Instance> Instances => Set<Instance>();
        internal DbSet<Measurement> Measurements => Set<Measurement>();
        internal DbSet<RepositoryLocation> RepositoryLocations => Set<RepositoryLocation>();
        internal DbSet<ReviewThreadEntity> ReviewThreads => Set<ReviewThreadEntity>();
        internal DbSet<ReviewCommentEntity> ReviewComments => Set<ReviewCommentEntity>();
        internal DbSet<ReviewEventEntity> ReviewEvents => Set<ReviewEventEntity>();
        internal DbSet<ReviewParticipantEntity> ReviewParticipants => Set<ReviewParticipantEntity>();
        internal DbSet<Series> Series => Set<Series>();
        internal DbSet<Study> Studies => Set<Study>();
        internal DbSet<UnrealObject> UnrealObjects => Set<UnrealObject>();
        internal DbSet<User> Users => Set<User>();

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            foreach (var entry in ChangeTracker.Entries<AuditableEntityBase>())
            {
                if (entry.State == EntityState.Added)
                {
                    entry.Entity.CreatedAtUtc = DateTime.UtcNow;
                }

                if (entry.State == EntityState.Modified)
                {
                    entry.Entity.ModifiedAtUtc = DateTime.UtcNow;
                }
            }

            return await base.SaveChangesAsync(cancellationToken);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyConfigurationsFromAssembly(typeof(PersistenceDbContext).Assembly);
    }
}