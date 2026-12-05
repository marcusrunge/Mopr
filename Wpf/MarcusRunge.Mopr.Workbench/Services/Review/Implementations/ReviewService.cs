using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;

namespace MarcusRunge.Mopr.Workbench.Services.Review.Implementations
{
    internal sealed class ReviewService : CreateableBindableBase<IReviewService, ReviewService, IReviewBase>, IReviewService
    {
        private const int MaximumCommentLength = 4000;
        private IReviewBase? _base;
        private ICurrentUserContext CurrentUserContext => Base.Application.IdentityService?.CurrentUserContext ?? throw new InvalidOperationException("The current-user context has not been initialized.");
        private IMeasurementRepository MeasurementRepository => Base.Persistence.Measurement ?? throw new InvalidOperationException("The measurement repository has not been initialized.");
        private IReviewBase Base => _base ?? throw new InvalidOperationException("The review service has not been initialized.");
        private IReviewRepository ReviewRepository => Base.Persistence.Review ?? throw new InvalidOperationException("The review repository has not been initialized.");
        private IUserRepository UserRepository => Base.Persistence.User ?? throw new InvalidOperationException("The user repository has not been initialized.");

        public async Task<ReviewThread> CreateThreadAsync(CreateReviewThreadRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            await ValidateMeasurementSubjectAsync(request.Subject, cancellationToken);
            await ValidateOptionalActiveUserAsync(request.AssignedToUserId, cancellationToken);
            await ValidateOptionalActiveUserAsync(request.ResponseRequiredFromUserId, cancellationToken);
            int userId = await GetCurrentUserIdAsync(cancellationToken);
            DateTime now = DateTime.UtcNow;
            Guid threadId = Guid.NewGuid();
            var comment = new ReviewComment { Id = Guid.NewGuid(), ThreadId = threadId, AuthorUserId = userId, CreatedAtUtc = now, Text = ValidateComment(request.InitialComment) };
            var thread = new ReviewThread { Id = threadId, Subject = request.Subject, SubjectDisplayTextSnapshot = ValidateSnapshot(request.SubjectDisplayTextSnapshot), State = ReviewState.Open, Priority = request.Priority, CreatedByUserId = userId, CreatedAtUtc = now, AssignedToUserId = request.AssignedToUserId, ResponseRequiredFromUserId = request.ResponseRequiredFromUserId, ResponseDueAtUtc = NormalizeUtc(request.ResponseDueAtUtc), Version = 1, Comments = [comment] };
            await ReviewRepository.AddAsync(thread, cancellationToken);
            return thread;
        }

        public async Task<ReviewThread> AddCommentAsync(AddReviewCommentRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            ReviewThread current = await GetRequiredThreadAsync(request.ThreadId, cancellationToken);
            EnsureVersion(current, request.ExpectedVersion);
            if (current.State == ReviewState.Closed) throw new InvalidOperationException("A closed review thread cannot receive comments.");
            int userId = await GetCurrentUserIdAsync(cancellationToken);
            var comment = new ReviewComment { Id = Guid.NewGuid(), ThreadId = current.Id, AuthorUserId = userId, CreatedAtUtc = DateTime.UtcNow, Text = ValidateComment(request.Text) };
            ReviewThread updated = Clone(current); updated.State = current.State == ReviewState.Resolved ? ReviewState.InProgress : current.State; updated.ResponseRequiredFromUserId = current.ResponseRequiredFromUserId == userId ? current.CreatedByUserId : current.ResponseRequiredFromUserId; updated.Version++; updated.Comments = [.. current.Comments, comment];
            await ReviewRepository.UpdateAsync(updated, request.ExpectedVersion, cancellationToken);
            return updated;
        }

        public async Task<ReviewThread> RequestResponseAsync(RequestReviewResponseRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            await ValidateActiveUserAsync(request.RequestedUserId, cancellationToken);
            if (request.RequestedUserId <= 0) throw new ArgumentOutOfRangeException(nameof(request), request.RequestedUserId, "The requested persistent user identifier must be positive.");
            ReviewThread current = await GetRequiredThreadAsync(request.ThreadId, cancellationToken);
            EnsureVersion(current, request.ExpectedVersion);
            if (current.State == ReviewState.Closed) throw new InvalidOperationException("A closed review thread cannot request a response.");
            ReviewThread updated = Clone(current); updated.State = ReviewState.InProgress; updated.ResponseRequiredFromUserId = request.RequestedUserId; updated.ResponseDueAtUtc = NormalizeUtc(request.ResponseDueAtUtc); updated.Version++;
            await ReviewRepository.UpdateAsync(updated, request.ExpectedVersion, cancellationToken);
            return updated;
        }

        public async Task<ReviewThread> AssignAsync(AssignReviewRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            await ValidateOptionalActiveUserAsync(request.AssignedToUserId, cancellationToken);
            if (request.AssignedToUserId is <= 0) throw new ArgumentOutOfRangeException(nameof(request), request.AssignedToUserId, "The assigned persistent user identifier must be positive when supplied.");
            ReviewThread current = await GetRequiredThreadAsync(request.ThreadId, cancellationToken);
            EnsureVersion(current, request.ExpectedVersion);
            ReviewThread updated = Clone(current); updated.AssignedToUserId = request.AssignedToUserId; updated.Version++;
            await ReviewRepository.UpdateAsync(updated, request.ExpectedVersion, cancellationToken);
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
            ReviewThread updated = Clone(current);
            updated.State = request.NewState;
            updated.ResponseRequiredFromUserId = request.NewState is ReviewState.Resolved or ReviewState.Closed ? null : current.ResponseRequiredFromUserId;
            updated.ResolvedByUserId = request.NewState == ReviewState.Resolved ? userId : current.ResolvedByUserId;
            updated.ResolvedAtUtc = request.NewState == ReviewState.Resolved ? now : current.ResolvedAtUtc;
            updated.ClosedByUserId = request.NewState == ReviewState.Closed ? userId : null;
            updated.ClosedAtUtc = request.NewState == ReviewState.Closed ? now : null;
            updated.Version++;
            await ReviewRepository.UpdateAsync(updated, request.ExpectedVersion, cancellationToken);
            return updated;
        }

        public Task<ReviewThread?> GetThreadAsync(Guid threadId, CancellationToken cancellationToken) => ReviewRepository.GetAsync(threadId, cancellationToken);
        public async Task<IReadOnlyList<ReviewThread>> GetThreadsForSubjectAsync(ReviewSubjectReference subject, CancellationToken cancellationToken) { await ValidateMeasurementSubjectAsync(subject, cancellationToken); return await ReviewRepository.GetForSubjectAsync(subject, cancellationToken); }
        public async Task<IReadOnlyList<ReviewThread>> GetResponseRequiredForCurrentUserAsync(CancellationToken cancellationToken) => await ReviewRepository.GetResponseRequiredForUserAsync(await GetCurrentUserIdAsync(cancellationToken), cancellationToken);

        protected override void OnCreate(IReviewBase @base) => _base = @base ?? throw new ArgumentNullException(nameof(@base));

        protected override Task OnCreateAsync(IReviewBase @base, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        private async Task ValidateMeasurementSubjectAsync(ReviewSubjectReference subject, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(subject);
            subject.Validate();
            if (subject.SubjectType != ReviewSubjectType.Measurement) throw new InvalidOperationException($"Review subject type '{subject.SubjectType}' is not supported.");
            Measurement measurement = await MeasurementRepository.GetByEntityIdAsync(subject.SubjectEntityId, cancellationToken) ?? throw new InvalidOperationException($"Measurement '{subject.SubjectEntityId}' does not exist.");
            Instance instance = measurement.Instance ?? throw new InvalidOperationException($"Measurement '{subject.SubjectEntityId}' has no DICOM instance context.");
            Series series = instance.Series ?? throw new InvalidOperationException($"Measurement '{subject.SubjectEntityId}' has no DICOM series context.");
            Study study = series.Study ?? throw new InvalidOperationException($"Measurement '{subject.SubjectEntityId}' has no DICOM study context.");
            if (!string.Equals(study.StudyInstanceUid, subject.StudyInstanceUid, StringComparison.Ordinal) || !string.Equals(series.SeriesInstanceUid, subject.SeriesInstanceUid, StringComparison.Ordinal) || !string.Equals(instance.SopInstanceUid, subject.SopInstanceUid, StringComparison.Ordinal) || measurement.FrameIndex != subject.FrameIndex) throw new InvalidOperationException($"Measurement '{subject.SubjectEntityId}' does not belong to the supplied DICOM context.");
        }

        private async Task ValidateOptionalActiveUserAsync(int? userId, CancellationToken cancellationToken)
        {
            if (userId.HasValue) await ValidateActiveUserAsync(userId.Value, cancellationToken);
        }

        private async Task ValidateActiveUserAsync(int userId, CancellationToken cancellationToken)
        {
            if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
            User user = await UserRepository.GetByIdAsync(userId, cancellationToken) ?? throw new InvalidOperationException($"MOPR user '{userId}' does not exist.");
            if (!user.IsActive) throw new InvalidOperationException($"MOPR user '{userId}' is inactive and cannot participate in reviews.");
        }

        private static ReviewThread Clone(ReviewThread source) => new()
        {
            Id = source.Id, Subject = source.Subject, SubjectDisplayTextSnapshot = source.SubjectDisplayTextSnapshot, State = source.State, Priority = source.Priority, CreatedByUserId = source.CreatedByUserId, CreatedAtUtc = source.CreatedAtUtc, AssignedToUserId = source.AssignedToUserId, ResponseRequiredFromUserId = source.ResponseRequiredFromUserId, ResponseDueAtUtc = source.ResponseDueAtUtc, ResolvedByUserId = source.ResolvedByUserId, ResolvedAtUtc = source.ResolvedAtUtc, ClosedByUserId = source.ClosedByUserId, ClosedAtUtc = source.ClosedAtUtc, Version = source.Version, Comments = [.. source.Comments]
        };

        private async Task<int> GetCurrentUserIdAsync(CancellationToken cancellationToken) { var user = await CurrentUserContext.GetCurrentUserAsync(cancellationToken); if (user is null || !user.IsActive) throw new InvalidOperationException("An active persistent MOPR user is required for review operations."); return user.Id; }
        private async Task<ReviewThread> GetRequiredThreadAsync(Guid threadId, CancellationToken cancellationToken) => await ReviewRepository.GetAsync(threadId, cancellationToken) ?? throw new KeyNotFoundException($"Review thread '{threadId}' was not found.");
        private static string ValidateComment(string value) { if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("The review comment must not be empty.", nameof(value)); string normalized = value.Replace("\r\n", "\n").Replace('\r', '\n').Trim(); if (normalized.Length > MaximumCommentLength) throw new ArgumentException($"The review comment must not exceed {MaximumCommentLength} characters.", nameof(value)); return normalized; }
        private static string ValidateSnapshot(string value) => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("The review subject display text must not be empty.", nameof(value)) : value.Trim();
        private static DateTime? NormalizeUtc(DateTime? value) => value.HasValue ? value.Value.Kind == DateTimeKind.Utc ? value : value.Value.ToUniversalTime() : null;
        private static void EnsureVersion(ReviewThread thread, int expectedVersion) { if (thread.Version != expectedVersion) throw new InvalidOperationException($"The review thread was changed by another operation. Expected version {expectedVersion}, current version {thread.Version}."); }
        private static void EnsureStateTransition(ReviewState current, ReviewState next) { bool valid = (current, next) switch { (ReviewState.Open, ReviewState.InProgress or ReviewState.Resolved or ReviewState.Closed) => true, (ReviewState.InProgress, ReviewState.Open or ReviewState.Resolved or ReviewState.Closed) => true, (ReviewState.Resolved, ReviewState.Open or ReviewState.InProgress or ReviewState.Closed) => true, (ReviewState.Closed, ReviewState.Open) => true, _ => false }; if (!valid) throw new InvalidOperationException($"Review state transition from '{current}' to '{next}' is not allowed."); }
    }
}
