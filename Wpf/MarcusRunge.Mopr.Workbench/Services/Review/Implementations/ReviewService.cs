using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Review.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Review.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Review.Models;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Implementations
{
    public sealed class ReviewService(ICurrentUserContext currentUserContext, IReviewStore store) : IReviewService
    {
        private const int MaximumCommentLength = 4000;
        private readonly ICurrentUserContext _currentUserContext = currentUserContext ?? throw new ArgumentNullException(nameof(currentUserContext));
        private readonly IReviewStore _store = store ?? throw new ArgumentNullException(nameof(store));

        public async Task<ReviewThread> CreateThreadAsync(CreateReviewThreadRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.Subject.Validate();
            int userId = await GetCurrentUserIdAsync(cancellationToken);
            DateTime now = DateTime.UtcNow;
            Guid threadId = Guid.NewGuid();
            var comment = new ReviewComment(Guid.NewGuid(), threadId, userId, now, ValidateComment(request.InitialComment));
            var thread = new ReviewThread(threadId, request.Subject, ValidateSnapshot(request.SubjectDisplayTextSnapshot), ReviewState.Open, request.Priority, userId, now, request.AssignedToUserId, request.ResponseRequiredFromUserId, NormalizeUtc(request.ResponseDueAtUtc), null, null, null, null, 1, [comment]);
            await _store.AddAsync(thread, cancellationToken);
            return thread;
        }

        public async Task<ReviewThread> AddCommentAsync(AddReviewCommentRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            ReviewThread current = await GetRequiredThreadAsync(request.ThreadId, cancellationToken);
            EnsureVersion(current, request.ExpectedVersion);
            if (current.State == ReviewState.Closed) throw new InvalidOperationException("A closed review thread cannot receive comments.");
            int userId = await GetCurrentUserIdAsync(cancellationToken);
            var comment = new ReviewComment(Guid.NewGuid(), current.Id, userId, DateTime.UtcNow, ValidateComment(request.Text));
            ReviewThread updated = current with { State = current.State == ReviewState.Resolved ? ReviewState.InProgress : current.State, ResponseRequiredFromUserId = current.ResponseRequiredFromUserId == userId ? current.CreatedByUserId : current.ResponseRequiredFromUserId, Version = current.Version + 1, Comments = [.. current.Comments, comment] };
            await _store.UpdateAsync(updated, request.ExpectedVersion, cancellationToken);
            return updated;
        }

        public async Task<ReviewThread> RequestResponseAsync(RequestReviewResponseRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.RequestedUserId <= 0) throw new ArgumentOutOfRangeException(nameof(request), request.RequestedUserId, "The requested persistent user identifier must be positive.");
            ReviewThread current = await GetRequiredThreadAsync(request.ThreadId, cancellationToken);
            EnsureVersion(current, request.ExpectedVersion);
            if (current.State == ReviewState.Closed) throw new InvalidOperationException("A closed review thread cannot request a response.");
            ReviewThread updated = current with { State = ReviewState.InProgress, ResponseRequiredFromUserId = request.RequestedUserId, ResponseDueAtUtc = NormalizeUtc(request.ResponseDueAtUtc), Version = current.Version + 1 };
            await _store.UpdateAsync(updated, request.ExpectedVersion, cancellationToken);
            return updated;
        }

        public async Task<ReviewThread> AssignAsync(AssignReviewRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.AssignedToUserId is <= 0) throw new ArgumentOutOfRangeException(nameof(request), request.AssignedToUserId, "The assigned persistent user identifier must be positive when supplied.");
            ReviewThread current = await GetRequiredThreadAsync(request.ThreadId, cancellationToken);
            EnsureVersion(current, request.ExpectedVersion);
            ReviewThread updated = current with { AssignedToUserId = request.AssignedToUserId, Version = current.Version + 1 };
            await _store.UpdateAsync(updated, request.ExpectedVersion, cancellationToken);
            return updated;
        }

        public async Task<ReviewThread> ChangeStateAsync(ChangeReviewStateRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            ReviewThread current = await GetRequiredThreadAsync(request.ThreadId, cancellationToken);
            EnsureVersion(current, request.ExpectedVersion);
            EnsureStateTransition(current.State, request.NewState);
            int userId = await GetCurrentUserIdAsync(cancellationToken);
            DateTime now = DateTime.UtcNow;
            ReviewThread updated = current with { State = request.NewState, ResponseRequiredFromUserId = request.NewState is ReviewState.Resolved or ReviewState.Closed ? null : current.ResponseRequiredFromUserId, ResolvedByUserId = request.NewState == ReviewState.Resolved ? userId : current.ResolvedByUserId, ResolvedAtUtc = request.NewState == ReviewState.Resolved ? now : current.ResolvedAtUtc, ClosedByUserId = request.NewState == ReviewState.Closed ? userId : null, ClosedAtUtc = request.NewState == ReviewState.Closed ? now : null, Version = current.Version + 1 };
            await _store.UpdateAsync(updated, request.ExpectedVersion, cancellationToken);
            return updated;
        }

        public Task<ReviewThread?> GetThreadAsync(Guid threadId, CancellationToken cancellationToken) => _store.GetAsync(threadId, cancellationToken);
        public Task<IReadOnlyList<ReviewThread>> GetThreadsForSubjectAsync(ReviewSubjectReference subject, CancellationToken cancellationToken) { ArgumentNullException.ThrowIfNull(subject); subject.Validate(); return _store.GetForSubjectAsync(subject, cancellationToken); }
        public async Task<IReadOnlyList<ReviewThread>> GetResponseRequiredForCurrentUserAsync(CancellationToken cancellationToken) => await _store.GetResponseRequiredForUserAsync(await GetCurrentUserIdAsync(cancellationToken), cancellationToken);

        private async Task<int> GetCurrentUserIdAsync(CancellationToken cancellationToken) { var user = await _currentUserContext.GetCurrentUserAsync(cancellationToken); if (user is null || !user.IsActive) throw new InvalidOperationException("An active persistent MOPR user is required for review operations."); return user.Id; }
        private async Task<ReviewThread> GetRequiredThreadAsync(Guid threadId, CancellationToken cancellationToken) => await _store.GetAsync(threadId, cancellationToken) ?? throw new KeyNotFoundException($"Review thread '{threadId}' was not found.");
        private static string ValidateComment(string value) { if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("The review comment must not be empty.", nameof(value)); string normalized = value.Replace("\r\n", "\n").Replace('\r', '\n').Trim(); if (normalized.Length > MaximumCommentLength) throw new ArgumentException($"The review comment must not exceed {MaximumCommentLength} characters.", nameof(value)); return normalized; }
        private static string ValidateSnapshot(string value) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("The review subject display text must not be empty.", nameof(value)) : value.Trim();
        private static DateTime? NormalizeUtc(DateTime? value) => value.HasValue ? value.Value.Kind == DateTimeKind.Utc ? value : value.Value.ToUniversalTime() : null;
        private static void EnsureVersion(ReviewThread thread, int expectedVersion) { if (thread.Version != expectedVersion) throw new InvalidOperationException($"The review thread was changed by another operation. Expected version {expectedVersion}, current version {thread.Version}."); }
        private static void EnsureStateTransition(ReviewState current, ReviewState next) { bool valid = (current, next) switch { (ReviewState.Open, ReviewState.InProgress or ReviewState.Resolved or ReviewState.Closed) => true, (ReviewState.InProgress, ReviewState.Open or ReviewState.Resolved or ReviewState.Closed) => true, (ReviewState.Resolved, ReviewState.InProgress or ReviewState.Closed) => true, (ReviewState.Closed, ReviewState.Open) => true, _ => false }; if (!valid) throw new InvalidOperationException($"Review state transition from '{current}' to '{next}' is not allowed."); }
    }
}
