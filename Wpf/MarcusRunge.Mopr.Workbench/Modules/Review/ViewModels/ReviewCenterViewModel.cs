using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Modules.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Modules.Review.Models;
using MarcusRunge.Mopr.Workbench.Modules.Review.Properties;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using System.Collections.ObjectModel;
using System.Globalization;

namespace MarcusRunge.Mopr.Workbench.Modules.Review.ViewModels
{
    public sealed class ReviewCenterViewModel(IReview review, ILifetimeService lifetimeService, ICore core, IReviewWindowService reviewWindowService, IReviewSubjectNavigationService subjectNavigationService) : BindableBase
    {
        public DelegateCommand<object?>? _selectedReviewChangedCommand;
        private readonly HashSet<string> _activeFilters = [];
        private readonly CancellationToken _applicationStopping = (lifetimeService ?? throw new ArgumentNullException(nameof(lifetimeService))).ApplicationStopping;
        private readonly ICore _core = core ?? throw new ArgumentNullException(nameof(core));
        private readonly IReviewService _reviewService = review?.ReviewService ?? throw new InvalidOperationException("The review service is not available.");
        private readonly IReviewWindowService _reviewWindowService = reviewWindowService ?? throw new ArgumentNullException(nameof(reviewWindowService));
        private readonly IReviewSubjectNavigationService _subjectNavigationService = subjectNavigationService ?? throw new ArgumentNullException(nameof(subjectNavigationService));
        private readonly IReviewWorkspaceService _workspaceService = review.WorkspaceService ?? throw new InvalidOperationException("The review workspace service is not available.");
        private DelegateCommand? _activateImagingCommand, _assignToMeCommand, _backToImagingCommand, _assignCommand, _closeCommand, _followCommand, _refreshCommand, _reopenCommand, _resolveCommand, _sendCommentCommand, _toggleFollowingCommand, _unfollowCommand;
        private string _commentText = string.Empty, _errorMessage = string.Empty;
        private int _currentUserId;
        private bool _isBusy;
        private bool _isSynchronizingTimelineSelection;
        private ReviewUserOption? _selectedAssignee;
        private ReviewCommentDisplayItem? _selectedCommentItem;
        private ReviewThread? _selectedReview;
        private ReviewTimelineItem? _selectedTimelineItem;
        private DelegateCommand<string?>? _toggleFilterCommand;
        public static string Title => Resources.ReviewCenter_Title;
        public DelegateCommand ActivateImagingCommand => _activateImagingCommand ??= new DelegateCommand(ActivateImaging, () => SelectedReview is not null);
        public ObservableCollection<ReviewUserOption> ActiveUsers { get; } = [];
        public ObservableCollection<ReviewThread> AllReviews { get; } = [];
        public DelegateCommand AssignCommand => _assignCommand ??= new DelegateCommand(async () => await AssignAsync(), () => !IsBusy && SelectedReview is not null && SelectedAssignee is not null);
        public ObservableCollection<ReviewThread> AssignedToMe { get; } = [];
        public string AssigneeDisplayText => ResolveUserDisplayName(SelectedReview?.AssignedToUserId);
        public DelegateCommand AssignToMeCommand => _assignToMeCommand ??= new DelegateCommand(async () => await AssignToUserAsync(_currentUserId), () => !IsBusy && SelectedReview is not null && _currentUserId > 0 && SelectedReview.AssignedToUserId != _currentUserId);
        public DelegateCommand BackToImagingCommand => _backToImagingCommand ??= new DelegateCommand(() => _reviewWindowService.CloseAndActivateImaging());
        public bool CanChangeCurrentUserFollowing => !IsBusy && SelectedReview is not null && GetCurrentParticipant() is not null && !IsCurrentUserFollowingMandatory;
        public DelegateCommand CloseCommand => _closeCommand ??= new DelegateCommand(async () => await ChangeStateAsync(ReviewState.Closed), () => CanChangeState(ReviewState.Closed));
        public ObservableCollection<ReviewCommentDisplayItem> CommentItems { get; } = [];
        public string CommentText { get => _commentText; set { if (SetProperty(ref _commentText, value ?? string.Empty)) { RaisePropertyChanged(nameof(HasUnsavedDraft)); SendCommentCommand.RaiseCanExecuteChanged(); } } }
        public string CreatedAtDisplayText => SelectedReview is null ? string.Empty : SelectedReview.CreatedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        public ObservableCollection<ReviewThread> CreatedByMe { get; } = [];
        public string CreatorDisplayText => ResolveUserDisplayName(SelectedReview?.CreatedByUserId);
        public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
        public ObservableCollection<ReviewThread> FilteredReviews { get; } = [];
        public DelegateCommand FollowCommand => _followCommand ??= new DelegateCommand(async () => await SetFollowingAsync(true), () => CanSetFollowing(true));
        public bool HasUnsavedDraft => !string.IsNullOrWhiteSpace(CommentText);
        public bool IsAllFilterActive => _activeFilters.Count == 0;
        public bool IsAssignedFilterActive => _activeFilters.Contains("Assigned");
        public bool IsBusy { get => _isBusy; private set { if (SetProperty(ref _isBusy, value)) RaiseCommandStates(); } }
        public bool IsClosedFilterActive => _activeFilters.Contains("Closed");
        public bool IsCreatedFilterActive => _activeFilters.Contains("Created");
        public bool IsCurrentUserFollowing => IsCurrentUserFollowingMandatory || GetCurrentParticipant()?.IncludeInMyReviews == true;
        public bool IsCurrentUserFollowingMandatory => SelectedReview is { } selected && _currentUserId > 0 && (selected.CreatedByUserId == _currentUserId || selected.AssignedToUserId == _currentUserId);
        public bool IsOverdueFilterActive => _activeFilters.Contains("Overdue");
        public bool IsResponseRequiredFilterActive => _activeFilters.Contains("ResponseRequired");
        public ObservableCollection<ReviewThread> OverdueResponses { get; } = [];
        public ObservableCollection<ReviewThread> RecentlyClosed { get; } = [];
        public DelegateCommand RefreshCommand => _refreshCommand ??= new DelegateCommand(async () => await LoadAsync(), () => !IsBusy);
        public DelegateCommand ReopenCommand => _reopenCommand ??= new DelegateCommand(async () => await ChangeStateAsync(ReviewState.Open), () => CanChangeState(ReviewState.Open));
        public DelegateCommand ResolveCommand => _resolveCommand ??= new DelegateCommand(async () => await ChangeStateAsync(ReviewState.Resolved), () => CanChangeState(ReviewState.Resolved));
        public ObservableCollection<ReviewThread> ResponseRequiredFromMe { get; } = [];
        public ReviewUserOption? SelectedAssignee { get => _selectedAssignee; set { if (SetProperty(ref _selectedAssignee, value)) AssignCommand.RaiseCanExecuteChanged(); } }
        public ReviewCommentDisplayItem? SelectedCommentItem { get => _selectedCommentItem; set { if (SetProperty(ref _selectedCommentItem, value)) SynchronizeTimelineFromComment(value); } }
        public ReviewThread? SelectedReview { get => _selectedReview; set { if (SetProperty(ref _selectedReview, value)) { SynchronizeSelectedAssignee(); RebuildCommentItems(); RaisePropertyChanged(nameof(AssigneeDisplayText)); RaisePropertyChanged(nameof(CreatorDisplayText)); RaisePropertyChanged(nameof(CreatedAtDisplayText)); RaiseFollowingProperties(); RaiseCommandStates(); } } }
        public DelegateCommand<object?> SelectedReviewChangedCommand => _selectedReviewChangedCommand ??= new DelegateCommand<object?>(async (o)=>await SelectedReviewChangedAsync(o));
        public ReviewTimelineItem? SelectedTimelineItem { get => _selectedTimelineItem; set { if (SetProperty(ref _selectedTimelineItem, value)) SynchronizeCommentFromTimeline(value); } }
        public DelegateCommand SendCommentCommand => _sendCommentCommand ??= new DelegateCommand(async () => await SendCommentAsync(), CanSendComment);
        public ObservableCollection<ReviewTimelineItem> TimelineItems { get; } = [];
        public DelegateCommand<string?> ToggleFilterCommand => _toggleFilterCommand ??= new DelegateCommand<string?>(ToggleFilter);
        public DelegateCommand ToggleFollowingCommand => _toggleFollowingCommand ??= new DelegateCommand(async () => await SetFollowingAsync(!IsCurrentUserFollowing), () => CanChangeCurrentUserFollowing);
        public DelegateCommand UnfollowCommand => _unfollowCommand ??= new DelegateCommand(async () => await SetFollowingAsync(false), () => CanSetFollowing(false));

        public async void SetRequestedReview(Guid? reviewThreadId) => await ExecuteAsync(token => LoadCoreAsync(reviewThreadId, token));

        private static Dictionary<Guid, Guid> MatchLegacyComments(IReadOnlyList<ReviewEvent> events, IEnumerable<ReviewCommentDisplayItem> comments)
        {
            var result = new Dictionary<Guid, Guid>();
            HashSet<Guid> linkedCommentIds = [.. events.Where(value => value.RelatedEntityId.HasValue).Select(value => value.RelatedEntityId!.Value)];
            List<ReviewEvent> candidates = [.. events.Where(value => !value.RelatedEntityId.HasValue && value.EventType is ReviewEventType.Created or ReviewEventType.Updated).OrderBy(value => value.EventType == ReviewEventType.Created).ThenBy(value => value.OccurredAtUtc)];

            foreach (ReviewCommentDisplayItem comment in comments.Where(value => !linkedCommentIds.Contains(value.Comment.Id)).OrderBy(value => value.Comment.CreatedAtUtc))
            {
                // Legacy audit rows did not persist RelatedEntityId and their actor can describe the workflow owner rather than the comment author. Time proximity is the only stable historical correlation available. Prefer Updated over Created so the creation marker remains intact whenever possible.
                ReviewEvent? match = candidates.OrderBy(value => Math.Abs((value.OccurredAtUtc - comment.Comment.CreatedAtUtc).TotalSeconds)).ThenBy(value => value.EventType == ReviewEventType.Created).FirstOrDefault();
                if (match is null || Math.Abs((match.OccurredAtUtc - comment.Comment.CreatedAtUtc).TotalMinutes) > 5.0) continue;
                result.Add(match.Id, comment.Comment.Id);
                candidates.Remove(match);
            }

            return result;
        }

        private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> values) { target.Clear(); foreach (T value in values) target.Add(value); }

        private void ActivateImaging()
        {
            if (SelectedReview is not { } review) return;
            _ = ExecuteAsync(async cancellationToken =>
            {
                ReviewSubjectNavigationResult result = await _subjectNavigationService.NavigateAsync(review.Subject, cancellationToken);
                if (!result.IsSuccessful) ErrorMessage = result.UserMessage;
            });
        }

        private void ApplyFilters()
        {
            IEnumerable<ReviewThread> source = _activeFilters.Count == 0 ? AllReviews : _activeFilters.SelectMany(filter => filter switch { "ResponseRequired" => ResponseRequiredFromMe, "Assigned" => AssignedToMe, "Created" => CreatedByMe, "Overdue" => OverdueResponses, "Closed" => RecentlyClosed, _ => [] }).GroupBy(value => value.Id).Select(value => value.First());
            Replace(FilteredReviews, source);
        }

        private Task AssignAsync() => SelectedAssignee is null ? Task.CompletedTask : AssignToUserAsync(SelectedAssignee.UserId);

        private async Task AssignToUserAsync(int userId)
        {
            if (SelectedReview is not { } selected || userId <= 0 || selected.AssignedToUserId == userId) return;
            await ExecuteAsync(async token =>
            {
                ReviewThread updated = await _reviewService.AssignAsync(new AssignReviewRequest { ThreadId = selected.Id, ExpectedVersion = selected.Version, AssignedToUserId = userId }, token);
                if (updated.AssignedToUserId != userId) throw new InvalidOperationException($"The review assignment was not persisted for user '{userId}'.");
                await LoadCoreAsync(updated.Id, token);
            });
        }

        private bool CanChangeState(ReviewState target) => !IsBusy && SelectedReview is { } review && (target switch
        {
            ReviewState.Open => review.State is ReviewState.Resolved or ReviewState.Closed,
            ReviewState.Resolved => review.State is ReviewState.Open or ReviewState.InProgress,
            ReviewState.Closed => review.State is ReviewState.Open or ReviewState.InProgress or ReviewState.Resolved,
            _ => false
        });

        private bool CanSendComment() => !IsBusy && SelectedReview is { State: not ReviewState.Closed } && !string.IsNullOrWhiteSpace(CommentText);

        private bool CanSetFollowing(bool include)
        {
            if (IsBusy || SelectedReview is null) return false;
            ReviewParticipant? participant = GetCurrentParticipant();
            if (participant is null || participant.IncludeInMyReviews == include) return false;
            return include || !IsCurrentUserFollowingMandatory;
        }

        private async Task ChangeStateAsync(ReviewState state)
        {
            if (SelectedReview is not { } selected) return;
            await ExecuteAsync(async token => { ReviewThread updated = await _reviewService.ChangeStateAsync(new ChangeReviewStateRequest { ThreadId = selected.Id, ExpectedVersion = selected.Version, NewState = state }, token); await LoadCoreAsync(updated.Id, token); });
        }

        private ReviewTimelineItem CreateTimelineItem(ReviewEvent value, Guid? relatedEntityId)
        {
            ReviewEventType displayEventType = value.EventType;
            string title = displayEventType switch
            {
                ReviewEventType.Created => Resources.Review_TimelineCreated,
                ReviewEventType.CommentAdded => Resources.Review_TimelineCommentAdded,
                ReviewEventType.AssigneeChanged => Resources.Review_TimelineAssigneeChanged,
                ReviewEventType.PriorityChanged => Resources.Review_TimelinePriorityChanged,
                ReviewEventType.ResponseRequested => Resources.Review_TimelineResponseRequested,
                ReviewEventType.ResponseDueDateChanged => Resources.Review_TimelineDueDateChanged,
                ReviewEventType.StateChanged => Resources.Review_TimelineStateChanged,
                ReviewEventType.FollowingEnabled => Resources.Review_TimelineFollowingEnabled,
                ReviewEventType.FollowingDisabled => Resources.Review_TimelineFollowingDisabled,
                _ => Resources.Review_TimelineUpdated
            };
            string description = value.EventType == ReviewEventType.AssigneeChanged ? $"{ResolveAuditUserDisplayName(value.PreviousValue)} → {ResolveAuditUserDisplayName(value.NewValue)}" : string.IsNullOrWhiteSpace(value.PreviousValue) && string.IsNullOrWhiteSpace(value.NewValue) ? string.Empty : $"{value.PreviousValue ?? "—"} → {value.NewValue ?? "—"}";
            return new ReviewTimelineItem(value.Id, displayEventType, title, description, ResolveUserDisplayName(value.ActorUserId), value.OccurredAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), relatedEntityId, value.OccurredAtUtc);
        }

        private async Task ExecuteAsync(Func<CancellationToken, Task> operation) { if (IsBusy) return; IsBusy = true; ErrorMessage = string.Empty; try { await operation(_applicationStopping); } catch (Exception exception) { ErrorMessage = exception.Message; } finally { IsBusy = false; } }

        private ReviewParticipant? GetCurrentParticipant() => SelectedReview?.Participants.FirstOrDefault(value => value.UserId == _currentUserId);

        private async Task LoadAsync() => await ExecuteAsync(token => LoadCoreAsync(SelectedReview?.Id, token));

        private async Task LoadCoreAsync(Guid? selectedId, CancellationToken token)
        {
            _currentUserId = await _reviewService.GetCurrentUserIdAsync(token);
            ReviewWorkspace workspace = await _workspaceService.LoadForCurrentUserAsync(token);
            Replace(ActiveUsers, await _reviewService.GetActiveUsersAsync(token));
            RebuildCommentItems();
            Replace(AllReviews, workspace.All); Replace(ResponseRequiredFromMe, workspace.ResponseRequiredFromMe); Replace(AssignedToMe, workspace.AssignedToMe); Replace(CreatedByMe, workspace.CreatedByMe); Replace(OverdueResponses, workspace.OverdueResponses); Replace(RecentlyClosed, workspace.RecentlyClosed);
            ApplyFilters();
            SelectedReview = selectedId.HasValue ? FilteredReviews.FirstOrDefault(value => value.Id == selectedId.Value) ?? AllReviews.FirstOrDefault(value => value.Id == selectedId.Value) : FilteredReviews.FirstOrDefault();
            SynchronizeSelectedAssignee();
            await LoadTimelineAsync(token);
        }

        private async Task LoadTimelineAsync(CancellationToken cancellationToken)
        {
            TimelineItems.Clear();
            if (SelectedReview is null) return;

            IReadOnlyList<ReviewEvent> events = await _reviewService.GetEventsAsync(SelectedReview.Id, cancellationToken);
            Dictionary<Guid, Guid> legacyCommentLinks = MatchLegacyComments(events, CommentItems);

            foreach (ReviewEvent value in events.OrderByDescending(eventValue => eventValue.OccurredAtUtc).ThenByDescending(eventValue => eventValue.Id))
            {
                Guid? relatedEntityId = value.RelatedEntityId ?? (legacyCommentLinks.TryGetValue(value.Id, out Guid commentId) ? commentId : null);
                TimelineItems.Add(CreateTimelineItem(value, relatedEntityId));
            }

            SelectedTimelineItem = SelectedCommentItem is null ? null : TimelineItems.FirstOrDefault(value => value.RelatedEntityId == SelectedCommentItem.Comment.Id);
        }

        private void RaiseCommandStates() { RefreshCommand.RaiseCanExecuteChanged(); ActivateImagingCommand.RaiseCanExecuteChanged(); AssignCommand.RaiseCanExecuteChanged(); AssignToMeCommand.RaiseCanExecuteChanged(); FollowCommand.RaiseCanExecuteChanged(); UnfollowCommand.RaiseCanExecuteChanged(); SendCommentCommand.RaiseCanExecuteChanged(); ResolveCommand.RaiseCanExecuteChanged(); CloseCommand.RaiseCanExecuteChanged(); ReopenCommand.RaiseCanExecuteChanged(); ToggleFollowingCommand.RaiseCanExecuteChanged(); }

        private void RaiseFilterProperties() { RaisePropertyChanged(nameof(IsAllFilterActive)); RaisePropertyChanged(nameof(IsResponseRequiredFilterActive)); RaisePropertyChanged(nameof(IsAssignedFilterActive)); RaisePropertyChanged(nameof(IsCreatedFilterActive)); RaisePropertyChanged(nameof(IsOverdueFilterActive)); RaisePropertyChanged(nameof(IsClosedFilterActive)); }

        private void RaiseFollowingProperties()
        {
            RaisePropertyChanged(nameof(IsCurrentUserFollowing));
            RaisePropertyChanged(nameof(CanChangeCurrentUserFollowing));
            RaisePropertyChanged(nameof(IsCurrentUserFollowingMandatory));
            ToggleFollowingCommand.RaiseCanExecuteChanged();
        }

        private void RebuildCommentItems()
        {
            CommentItems.Clear();
            SelectedCommentItem = null;
            if (SelectedReview is null) return;
            var users = ActiveUsers.ToDictionary(value => value.UserId);
            foreach (ReviewComment comment in SelectedReview.Comments)
            {
                string author = users.TryGetValue(comment.AuthorUserId, out ReviewUserOption? user) ? user.DisplayName : $"Benutzer #{comment.AuthorUserId}";
                CommentItems.Add(new ReviewCommentDisplayItem(comment, author, comment.CreatedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)));
            }
        }

        private string ResolveAuditUserDisplayName(string? persistedUserId) => int.TryParse(persistedUserId, out int userId) ? ResolveUserDisplayName(userId) : Resources.Review_NotAssigned;

        private string ResolveUserDisplayName(int? userId) => userId.HasValue ? ActiveUsers.FirstOrDefault(value => value.UserId == userId.Value)?.DisplayName ?? $"Benutzer #{userId.Value}" : "Nicht zugewiesen";

        private async Task SelectedReviewChangedAsync(object? obj) => await ExecuteAsync(async token => await LoadTimelineAsync(token));

        private async Task SendCommentAsync()
        {
            if (SelectedReview is not { } selected) return;
            string text = CommentText;
            await ExecuteAsync(async token => { ReviewThread updated = await _reviewService.AddCommentAsync(new AddReviewCommentRequest { ThreadId = selected.Id, ExpectedVersion = selected.Version, Text = text }, token); CommentText = string.Empty; await LoadCoreAsync(updated.Id, token); });
        }

        private async Task SetFollowingAsync(bool include)
        {
            if (SelectedReview is not { } selected) return;
            await ExecuteAsync(async token => { ReviewThread updated = await _reviewService.SetFollowingAsync(new SetReviewFollowingRequest { ThreadId = selected.Id, ExpectedVersion = selected.Version, IncludeInMyReviews = include }, token); await LoadCoreAsync(updated.Id, token); });
        }

        private void SynchronizeCommentFromTimeline(ReviewTimelineItem? timelineItem)
        {
            if (_isSynchronizingTimelineSelection) return;
            Guid? relatedEntityId = timelineItem?.RelatedEntityId;
            if (!relatedEntityId.HasValue) return;
            Guid commentId = relatedEntityId.Value;
            _isSynchronizingTimelineSelection = true;
            try
            {
                SelectedCommentItem = CommentItems.FirstOrDefault(value => value.Comment.Id == commentId);
                RaisePropertyChanged(nameof(SelectedCommentItem));
            }
            finally { _isSynchronizingTimelineSelection = false; }
        }

        private void SynchronizeSelectedAssignee()
        {
            SelectedAssignee = SelectedReview?.AssignedToUserId is int userId ? ActiveUsers.FirstOrDefault(value => value.UserId == userId) : null;
            RaisePropertyChanged(nameof(AssigneeDisplayText));
        }

        private void SynchronizeTimelineFromComment(ReviewCommentDisplayItem? commentItem)
        {
            if (_isSynchronizingTimelineSelection || commentItem is null) return;
            _isSynchronizingTimelineSelection = true;
            try
            {
                SelectedTimelineItem = TimelineItems.FirstOrDefault(value => value.RelatedEntityId == commentItem.Comment.Id);
                RaisePropertyChanged(nameof(SelectedTimelineItem));
            }
            finally { _isSynchronizingTimelineSelection = false; }
        }

        private void ToggleFilter(string? filter)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "All") _activeFilters.Clear();
            else if (!_activeFilters.Add(filter)) _activeFilters.Remove(filter);
            ApplyFilters();
            RaiseFilterProperties();
            SelectedReview = FilteredReviews.FirstOrDefault();
        }

        public sealed record ReviewCommentDisplayItem(ReviewComment Comment, string AuthorDisplayName, string CreatedAtDisplayText);
    }
}