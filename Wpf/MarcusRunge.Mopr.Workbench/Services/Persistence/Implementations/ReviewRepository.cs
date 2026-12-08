using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Implementations
{
    internal sealed class ReviewRepository : CreateableBindableBase<IReviewRepository, ReviewRepository, IPersistenceBase>, IReviewRepository
    {
        private IPersistenceBase? _base;
        
        private IPersistenceBase Base => _base ?? throw new InvalidOperationException("The review store has not been initialized.");
        
        public async Task<ReviewThread?> GetAsync(Guid threadId, CancellationToken cancellationToken)
        {
            await using var context = Base.CreateDbContext();
            ReviewThreadEntity? entity = await Query(context).SingleOrDefaultAsync(value => value.EntityId == threadId, cancellationToken);
            return entity is null ? null : Map(entity);
        }

        public async Task<IReadOnlyList<ReviewEvent>> GetEventsAsync(Guid threadId, CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfEqual(threadId, Guid.Empty);
            await using var context = Base.CreateDbContext();
            List<ReviewEventEntity> events = await context.ReviewEvents.AsNoTracking().Where(value => value.ReviewThread.EntityId == threadId).OrderBy(value => value.OccurredAtUtc).ThenBy(value => value.Id).ToListAsync(cancellationToken);
            return [.. events.Select(value => Map(value))];
        }

        public async Task<IReadOnlyList<ReviewThread>> GetForSubjectAsync(ReviewSubjectReference subject, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(subject);
            subject.Validate();
            await using var context = Base.CreateDbContext();
            List<ReviewThreadEntity> entities = await Query(context).Where(value => value.SubjectType == subject.SubjectType && value.SubjectEntityId == subject.SubjectEntityId && value.StudyInstanceUid == subject.StudyInstanceUid && value.SeriesInstanceUid == subject.SeriesInstanceUid && value.SopInstanceUid == subject.SopInstanceUid && value.FrameIndex == subject.FrameIndex).OrderByDescending(value => value.CreatedAtUtc).ToListAsync(cancellationToken);
            return [.. entities.Select(Map)];
        }

        public async Task<IReadOnlyList<ReviewThread>> GetResponseRequiredForUserAsync(int userId, CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
            await using var context = Base.CreateDbContext();
            List<ReviewThreadEntity> entities = await Query(context).Where(value => value.ResponseRequiredFromUserId == userId && value.State != ReviewState.Closed).OrderBy(value => value.ResponseDueAtUtc == null).ThenBy(value => value.ResponseDueAtUtc).ThenByDescending(value => value.Priority).ToListAsync(cancellationToken);
            return [.. entities.Select(Map)];
        }

        public async Task<IReadOnlyList<ReviewThread>> GetWorkspaceForUserAsync(int userId, DateTime recentlyClosedSinceUtc, CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
            DateTime normalizedSinceUtc = recentlyClosedSinceUtc.Kind == DateTimeKind.Utc ? recentlyClosedSinceUtc : recentlyClosedSinceUtc.ToUniversalTime();
            await using var context = Base.CreateDbContext();
            List<ReviewThreadEntity> entities = await Query(context).Where(value => value.ResponseRequiredFromUserId == userId || value.AssignedToUserId == userId || value.CreatedByUserId == userId || value.Participants.Any(participant => participant.UserId == userId && participant.IncludeInMyReviews) || value.State == ReviewState.Closed && value.ClosedAtUtc >= normalizedSinceUtc && (value.ClosedByUserId == userId || value.AssignedToUserId == userId || value.CreatedByUserId == userId)).OrderByDescending(value => value.Priority).ThenBy(value => value.ResponseDueAtUtc == null).ThenBy(value => value.ResponseDueAtUtc).ThenByDescending(value => value.CreatedAtUtc).ToListAsync(cancellationToken);
            return [.. entities.Select(Map)];
        }

        /// <inheritdoc/>
        public Task AddAsync(ReviewThread thread, CancellationToken cancellationToken) => Base.ExecuteAsync("Review.Add", token => AddCoreAsync(thread, token), cancellationToken);

        private async Task AddCoreAsync(ReviewThread thread, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(thread);
            await using var context = Base.CreateDbContext();
            if (await context.ReviewThreads.AnyAsync(value => value.EntityId == thread.Id, cancellationToken)) throw new InvalidOperationException($"Review thread '{thread.Id}' already exists.");
            ReviewThreadEntity entity = Map(thread);
            entity.Events.Add(CreateEvent(thread.CreatedByUserId, ReviewEventType.Created, thread.Version));
            context.ReviewThreads.Add(entity);
            await context.SaveChangesAsync(cancellationToken);
        }

        public Task UpdateAsync(ReviewThread thread, int expectedVersion, CancellationToken cancellationToken) => UpdateAsync(thread, expectedVersion, [], cancellationToken);

        public Task UpdateAsync(ReviewThread thread, int expectedVersion, IReadOnlyList<ReviewEvent> explicitAuditEvents, CancellationToken cancellationToken) => Base.ExecuteAsync("Review.Update", token => UpdateCoreAsync(thread, expectedVersion, explicitAuditEvents, token), cancellationToken);

        private async Task UpdateCoreAsync(ReviewThread thread, int expectedVersion, IReadOnlyList<ReviewEvent> explicitAuditEvents, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(thread);
            ArgumentNullException.ThrowIfNull(explicitAuditEvents);
            await using var context = Base.CreateDbContext();
            ReviewThreadEntity entity = await context.ReviewThreads.Include(value => value.Comments).Include(value => value.Participants).Include(value => value.Events).SingleOrDefaultAsync(value => value.EntityId == thread.Id, cancellationToken) ?? throw new KeyNotFoundException($"Review thread '{thread.Id}' was not found.");
            if (entity.Version != expectedVersion) throw new DbUpdateConcurrencyException($"Review thread '{thread.Id}' changed concurrently. Expected version {expectedVersion}, current version {entity.Version}.");
            int? previousAssignedToUserId = entity.AssignedToUserId;
            List<ReviewEventEntity> auditEvents = CreateAuditEvents(entity, thread);
            Apply(thread, entity);
            HashSet<Guid> persistedParticipantIds = [.. entity.Participants.Select(value => value.EntityId)];
            foreach (ReviewParticipant participant in thread.Participants.Where(value => !persistedParticipantIds.Contains(value.Id))) entity.Participants.Add(Map(participant));
            foreach (ReviewParticipantEntity participant in entity.Participants)
            {
                ReviewParticipant? source = thread.Participants.FirstOrDefault(value => value.Id == participant.EntityId);
                if (source is not null) { participant.Role = source.Role; participant.IncludeInMyReviews = source.IncludeInMyReviews; }
            }
            HashSet<Guid> persistedCommentIds = [.. entity.Comments.Select(value => value.EntityId)];
            foreach (ReviewComment comment in thread.Comments.Where(value => !persistedCommentIds.Contains(value.Id))) entity.Comments.Add(Map(comment));
            foreach (ReviewEventEntity auditEvent in auditEvents) entity.Events.Add(auditEvent);
            foreach (ReviewEvent auditEvent in explicitAuditEvents) entity.Events.Add(Map(auditEvent));
            context.Entry(entity).Property(value => value.Version).OriginalValue = expectedVersion;
            await context.SaveChangesAsync(cancellationToken);
        }

        protected override void OnCreate(IPersistenceBase @base) => _base = @base;
        protected override Task OnCreateAsync(IPersistenceBase @base, CancellationToken cancellationToken) => Task.CompletedTask;

        private static IQueryable<ReviewThreadEntity> Query(Contexts.PersistenceDbContext context) => context.ReviewThreads.AsNoTracking().Include(value => value.Comments.OrderBy(comment => comment.CreatedAtUtc)).Include(value => value.Participants);
        private static ReviewThread Map(ReviewThreadEntity value) => new()
        {
            Id = value.EntityId,
            Subject = new ReviewSubjectReference { SubjectType = value.SubjectType, SubjectEntityId = value.SubjectEntityId, StudyInstanceUid = value.StudyInstanceUid, SeriesInstanceUid = value.SeriesInstanceUid, SopInstanceUid = value.SopInstanceUid, FrameIndex = value.FrameIndex },
            SubjectDisplayTextSnapshot = value.SubjectDisplayTextSnapshot, State = value.State, Priority = value.Priority, CreatedByUserId = value.CreatedByUserId, CreatedAtUtc = value.CreatedAtUtc, AssignedToUserId = value.AssignedToUserId, ResponseRequiredFromUserId = value.ResponseRequiredFromUserId, ResponseDueAtUtc = value.ResponseDueAtUtc, ResolvedByUserId = value.ResolvedByUserId, ResolvedAtUtc = value.ResolvedAtUtc, ClosedByUserId = value.ClosedByUserId, ClosedAtUtc = value.ClosedAtUtc, Version = value.Version,
            Comments = [.. value.Comments.OrderBy(comment => comment.CreatedAtUtc).Select(comment => new ReviewComment { Id = comment.EntityId, ThreadId = value.EntityId, AuthorUserId = comment.AuthorUserId, CreatedAtUtc = comment.CreatedAtUtc, Text = comment.Text })],
            Participants = [.. value.Participants.Select(participant => new ReviewParticipant { Id = participant.EntityId, UserId = participant.UserId, Role = participant.Role, IncludeInMyReviews = participant.IncludeInMyReviews, AddedAtUtc = participant.AddedAtUtc, AddedByUserId = participant.AddedByUserId })]
        };
        private static ReviewThreadEntity Map(ReviewThread value) { var entity = new ReviewThreadEntity { EntityId = value.Id, Comments = [.. value.Comments.Select(comment => Map(comment))], Participants = [.. value.Participants.Select(participant => Map(participant))] }; Apply(value, entity); return entity; }
        private static ReviewCommentEntity Map(ReviewComment value) => new() { EntityId = value.Id, AuthorUserId = value.AuthorUserId, CreatedAtUtc = value.CreatedAtUtc, Text = value.Text };
        private static ReviewParticipantEntity Map(ReviewParticipant value) => new() { EntityId = value.Id, UserId = value.UserId, Role = value.Role, IncludeInMyReviews = value.IncludeInMyReviews, AddedAtUtc = value.AddedAtUtc, AddedByUserId = value.AddedByUserId };
        private static void Apply(ReviewThread source, ReviewThreadEntity target) { target.SubjectType = source.Subject.SubjectType; target.SubjectEntityId = source.Subject.SubjectEntityId; target.StudyInstanceUid = source.Subject.StudyInstanceUid; target.SeriesInstanceUid = source.Subject.SeriesInstanceUid; target.SopInstanceUid = source.Subject.SopInstanceUid; target.FrameIndex = source.Subject.FrameIndex; target.SubjectDisplayTextSnapshot = source.SubjectDisplayTextSnapshot; target.State = source.State; target.Priority = source.Priority; target.CreatedByUserId = source.CreatedByUserId; target.CreatedAtUtc = source.CreatedAtUtc; target.AssignedToUserId = source.AssignedToUserId; target.ResponseRequiredFromUserId = source.ResponseRequiredFromUserId; target.ResponseDueAtUtc = source.ResponseDueAtUtc; target.ResolvedByUserId = source.ResolvedByUserId; target.ResolvedAtUtc = source.ResolvedAtUtc; target.ClosedByUserId = source.ClosedByUserId; target.ClosedAtUtc = source.ClosedAtUtc; target.Version = source.Version; }
        private static ReviewEvent Map(ReviewEventEntity value)
        {
            AuditPayload? payload = string.IsNullOrWhiteSpace(value.DataJson) ? null : JsonSerializer.Deserialize<AuditPayload>(value.DataJson);
            ReviewEventType eventType = Enum.TryParse(value.EventType, true, out ReviewEventType parsed) ? parsed : ReviewEventType.Updated;
            return new ReviewEvent { Id = value.EntityId, EventType = eventType, ActorUserId = value.ActorUserId, AffectedUserId = payload?.AffectedUserId, OccurredAtUtc = value.OccurredAtUtc, RelatedEntityId = payload?.RelatedEntityId, PreviousValue = payload?.PreviousValue, NewValue = payload?.NewValue, ThreadVersion = payload?.Version ?? 0 };
        }

        private static ReviewEventEntity Map(ReviewEvent value) => new() { EntityId = value.Id, ActorUserId = value.ActorUserId, OccurredAtUtc = value.OccurredAtUtc, EventType = value.EventType.ToString(), DataJson = JsonSerializer.Serialize(new AuditPayload(value.AffectedUserId, value.RelatedEntityId, value.PreviousValue, value.NewValue, value.ThreadVersion)) };

        private static List<ReviewEventEntity> CreateAuditEvents(ReviewThreadEntity original, ReviewThread updated)
        {
            var events = new List<ReviewEventEntity>();
            int defaultActor = updated.ClosedByUserId ?? updated.ResolvedByUserId ?? updated.CreatedByUserId;
            if (original.Priority != updated.Priority) events.Add(CreateEvent(defaultActor, ReviewEventType.PriorityChanged, updated.Version, original.Priority.ToString(), updated.Priority.ToString()));
            if (original.ResponseRequiredFromUserId != updated.ResponseRequiredFromUserId) events.Add(CreateEvent(defaultActor, ReviewEventType.ResponseRequested, updated.Version, original.ResponseRequiredFromUserId?.ToString(), updated.ResponseRequiredFromUserId?.ToString(), updated.ResponseRequiredFromUserId));
            if (original.ResponseDueAtUtc != updated.ResponseDueAtUtc) events.Add(CreateEvent(defaultActor, ReviewEventType.ResponseDueDateChanged, updated.Version, original.ResponseDueAtUtc?.ToString("O"), updated.ResponseDueAtUtc?.ToString("O")));
            if (original.State != updated.State) events.Add(CreateEvent(defaultActor, ReviewEventType.StateChanged, updated.Version, original.State.ToString(), updated.State.ToString()));
            HashSet<Guid> persistedCommentIds = [.. original.Comments.Select(value => value.EntityId)];
            foreach (ReviewComment comment in updated.Comments.Where(value => !persistedCommentIds.Contains(value.Id))) events.Add(CreateEvent(comment.AuthorUserId, ReviewEventType.CommentAdded, updated.Version, relatedEntityId: comment.Id));
            foreach (ReviewParticipant participant in updated.Participants)
            {
                ReviewParticipantEntity? persisted = original.Participants.FirstOrDefault(value => value.EntityId == participant.Id);
                if (persisted is not null && persisted.IncludeInMyReviews != participant.IncludeInMyReviews) events.Add(CreateEvent(participant.UserId, participant.IncludeInMyReviews ? ReviewEventType.FollowingEnabled : ReviewEventType.FollowingDisabled, updated.Version, persisted.IncludeInMyReviews.ToString(), participant.IncludeInMyReviews.ToString(), participant.UserId));
            }
            return events;
        }

        private static ReviewEventEntity CreateEvent(int actorUserId, ReviewEventType eventType, int threadVersion, string? previousValue = null, string? newValue = null, int? affectedUserId = null, Guid? relatedEntityId = null) => new() { EntityId = Guid.NewGuid(), ActorUserId = actorUserId, OccurredAtUtc = DateTime.UtcNow, EventType = eventType.ToString(), DataJson = JsonSerializer.Serialize(new AuditPayload(affectedUserId, relatedEntityId, previousValue, newValue, threadVersion)) };

        private sealed record AuditPayload(int? AffectedUserId, Guid? RelatedEntityId, string? PreviousValue, string? NewValue, int Version);
    }
}
