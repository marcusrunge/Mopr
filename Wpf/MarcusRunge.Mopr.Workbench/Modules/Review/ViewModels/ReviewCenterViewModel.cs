using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Modules.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Modules.Review.Models;
using MarcusRunge.Mopr.Workbench.Modules.Review.Properties;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Data;

namespace MarcusRunge.Mopr.Workbench.Modules.Review.ViewModels
{
    public sealed class ReviewCenterViewModel : BindableBase
    {
        private readonly HashSet<string> _activeFilters = [];
        private readonly CancellationToken _applicationStopping;
        private readonly ICore _core;
        private readonly IApplicationCultureService _cultureService;
        private readonly IReviewService _reviewService;
        private readonly IPersistenceOperationState? _persistenceState;
        private readonly IReviewWindowService _reviewWindowService;
        private readonly IReviewSubjectNavigationService _subjectNavigationService;
        private readonly IReviewWorkspaceService _workspaceService;

        private DelegateCommand? _activateImagingCommand, _assignToMeCommand, _backToImagingCommand, _assignCommand, _closeCommand, _followCommand, _refreshCommand, _reopenCommand, _resolveCommand, _sendCommentCommand, _toggleFollowingCommand, _unfollowCommand;
        private DelegateCommand<object?>? _selectedReviewChangedCommand;
        private DelegateCommand<string?>? _toggleFilterCommand;

        private string _commentText = string.Empty, _errorMessage = string.Empty;
        private int _currentUserId;
        private bool _isBusy;
        private bool _isSynchronizingTimelineSelection;

        private Dictionary<Guid, Guid> _legacyCommentLinks = [];
        private IReadOnlyList<ReviewEvent> _loadedTimelineEvents = [];

        private ReviewUserOption? _selectedAssignee;
        private ReviewCommentDisplayItem? _selectedCommentItem;
        private ReviewThread? _selectedReview;
        private ReviewTimelineItem? _selectedTimelineItem;

        public ReviewCenterViewModel(            IReview review,            ILifetimeService lifetimeService,            ICore core,            IReviewWindowService reviewWindowService,            IReviewSubjectNavigationService subjectNavigationService,            IApplicationCultureService cultureService,            IApplication application)
        {
            ArgumentNullException.ThrowIfNull(review);

            _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
            _persistenceState = (application ?? throw new ArgumentNullException(nameof(application))).PersistenceOperationState;
            if (_persistenceState is not null) WeakEventManager<IPersistenceOperationState, PersistenceOperationStateChangedEventArgs>.AddHandler(_persistenceState, nameof(IPersistenceOperationState.StateChanged), OnPersistenceStateChanged);
            _applicationStopping = (lifetimeService ?? throw new ArgumentNullException(nameof(lifetimeService))).ApplicationStopping;
            _core = core ?? throw new ArgumentNullException(nameof(core));
            _reviewService = review.ReviewService ?? throw new InvalidOperationException("The review service is not available.");
            _reviewWindowService = reviewWindowService ?? throw new ArgumentNullException(nameof(reviewWindowService));
            _subjectNavigationService = subjectNavigationService ?? throw new ArgumentNullException(nameof(subjectNavigationService));
            _workspaceService = review.WorkspaceService ?? throw new InvalidOperationException("The review workspace service is not available.");

            WeakEventManager<IApplicationCultureService, ApplicationCultureChangedEventArgs>.AddHandler(                _cultureService,                nameof(IApplicationCultureService.CultureChanged),                OnCultureChanged);
        }

        public string Title => GetLocalizedResource(nameof(Resources.ReviewCenter_Title));

        public DelegateCommand ActivateImagingCommand => _activateImagingCommand ??= new DelegateCommand(ActivateImaging, () => SelectedReview is not null);
        public ObservableCollection<ReviewUserOption> ActiveUsers { get; } = [];
        public ObservableCollection<ReviewThread> AllReviews { get; } = [];

        public DelegateCommand AssignCommand => _assignCommand ??= new DelegateCommand(async () => await AssignAsync(), () => !IsBusy && !IsPersistenceBusy && SelectedReview is not null && SelectedAssignee is not null);
        public ObservableCollection<ReviewThread> AssignedToMe { get; } = [];
        public string AssigneeDisplayText => ResolveUserDisplayName(SelectedReview?.AssignedToUserId);

        public DelegateCommand AssignToMeCommand => _assignToMeCommand ??= new DelegateCommand(async () => await AssignToUserAsync(_currentUserId), () => !IsBusy && !IsPersistenceBusy && SelectedReview is not null && _currentUserId > 0 && SelectedReview.AssignedToUserId != _currentUserId);
        public DelegateCommand BackToImagingCommand => _backToImagingCommand ??= new DelegateCommand(() => _reviewWindowService.CloseAndActivateImaging());

        public bool CanChangeCurrentUserFollowing => !IsBusy && !IsPersistenceBusy && SelectedReview is not null && GetCurrentParticipant() is not null && !IsCurrentUserFollowingMandatory;
        public DelegateCommand CloseCommand => _closeCommand ??= new DelegateCommand(async () => await ChangeStateAsync(ReviewState.Closed), () => CanChangeState(ReviewState.Closed));

        public ObservableCollection<ReviewCommentDisplayItem> CommentItems { get; } = [];

        public string CommentText
        {
            get => _commentText;
            set
            {
                if (!SetProperty(ref _commentText, value ?? string.Empty)) return;
                RaisePropertyChanged(nameof(HasUnsavedDraft));
                SendCommentCommand.RaiseCanExecuteChanged();
            }
        }

        public string CreatedAtDisplayText => SelectedReview is null ? string.Empty : FormatDateTime(SelectedReview.CreatedAtUtc);

        public ObservableCollection<ReviewThread> CreatedByMe { get; } = [];
        public string CreatorDisplayText => ResolveUserDisplayName(SelectedReview?.CreatedByUserId);

        public string ErrorMessage
        {
            get => _errorMessage;
            private set => SetProperty(ref _errorMessage, value);
        }

        public ObservableCollection<ReviewThread> FilteredReviews { get; } = [];

        public DelegateCommand FollowCommand => _followCommand ??= new DelegateCommand(async () => await SetFollowingAsync(true), () => CanSetFollowing(true));

        public bool HasUnsavedDraft => !string.IsNullOrWhiteSpace(CommentText);
        public bool IsAllFilterActive => _activeFilters.Count == 0;
        public bool IsAssignedFilterActive => _activeFilters.Contains("Assigned");

        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (SetProperty(ref _isBusy, value)) RaiseCommandStates();
            }
        }

        public bool IsClosedFilterActive => _activeFilters.Contains("Closed");
        public bool IsCreatedFilterActive => _activeFilters.Contains("Created");
        public bool IsCurrentUserFollowing => IsCurrentUserFollowingMandatory || GetCurrentParticipant()?.IncludeInMyReviews == true;

        public bool IsCurrentUserFollowingMandatory =>
            SelectedReview is { } selected &&
            _currentUserId > 0 &&
            (selected.CreatedByUserId == _currentUserId || selected.AssignedToUserId == _currentUserId);

        public bool IsOverdueFilterActive => _activeFilters.Contains("Overdue");
        public bool IsResponseRequiredFilterActive => _activeFilters.Contains("ResponseRequired");

        public ObservableCollection<ReviewThread> OverdueResponses { get; } = [];
        public ObservableCollection<ReviewThread> RecentlyClosed { get; } = [];

        public DelegateCommand RefreshCommand => _refreshCommand ??= new DelegateCommand(async () => await LoadAsync(), () => !IsBusy && !IsPersistenceBusy);
        public DelegateCommand ReopenCommand => _reopenCommand ??= new DelegateCommand(async () => await ChangeStateAsync(ReviewState.Open), () => CanChangeState(ReviewState.Open));
        public DelegateCommand ResolveCommand => _resolveCommand ??= new DelegateCommand(async () => await ChangeStateAsync(ReviewState.Resolved), () => CanChangeState(ReviewState.Resolved));

        public ObservableCollection<ReviewThread> ResponseRequiredFromMe { get; } = [];

        public ReviewUserOption? SelectedAssignee
        {
            get => _selectedAssignee;
            set
            {
                if (SetProperty(ref _selectedAssignee, value)) AssignCommand.RaiseCanExecuteChanged();
            }
        }

        public ReviewCommentDisplayItem? SelectedCommentItem
        {
            get => _selectedCommentItem;
            set
            {
                if (SetProperty(ref _selectedCommentItem, value)) SynchronizeTimelineFromComment(value);
            }
        }

        public ReviewThread? SelectedReview
        {
            get => _selectedReview;
            set
            {
                if (!SetProperty(ref _selectedReview, value)) return;

                // Timeline data belongs to the selected review and must never be reused for another review.
                _loadedTimelineEvents = [];
                _legacyCommentLinks.Clear();
                Replace(TimelineItems, []);

                _isSynchronizingTimelineSelection = true;

                try
                {
                    SelectedTimelineItem = null;
                }
                finally
                {
                    _isSynchronizingTimelineSelection = false;
                }

                SynchronizeSelectedAssignee();
                RebuildCommentItems();

                RaisePropertyChanged(nameof(AssigneeDisplayText));
                RaisePropertyChanged(nameof(CreatorDisplayText));
                RaisePropertyChanged(nameof(CreatedAtDisplayText));

                RaiseFollowingProperties();
                RaiseCommandStates();
            }
        }

        public DelegateCommand<object?> SelectedReviewChangedCommand => _selectedReviewChangedCommand ??= new DelegateCommand<object?>(async value => await SelectedReviewChangedAsync(value));

        public ReviewTimelineItem? SelectedTimelineItem
        {
            get => _selectedTimelineItem;
            set
            {
                if (SetProperty(ref _selectedTimelineItem, value)) SynchronizeCommentFromTimeline(value);
            }
        }

        public DelegateCommand SendCommentCommand => _sendCommentCommand ??= new DelegateCommand(async () => await SendCommentAsync(), CanSendComment);

        public ObservableCollection<ReviewTimelineItem> TimelineItems { get; } = [];

        public DelegateCommand<string?> ToggleFilterCommand => _toggleFilterCommand ??= new DelegateCommand<string?>(ToggleFilter);
        public DelegateCommand ToggleFollowingCommand => _toggleFollowingCommand ??= new DelegateCommand(async () => await SetFollowingAsync(!IsCurrentUserFollowing), () => CanChangeCurrentUserFollowing);
        public DelegateCommand UnfollowCommand => _unfollowCommand ??= new DelegateCommand(async () => await SetFollowingAsync(false), () => CanSetFollowing(false));

        public async void SetRequestedReview(Guid? reviewThreadId) => await ExecuteAsync(token => LoadCoreAsync(reviewThreadId, token));

        private static Dictionary<Guid, Guid> MatchLegacyComments(IReadOnlyList<ReviewEvent> events, IEnumerable<ReviewCommentDisplayItem> comments)
        {
            var result = new Dictionary<Guid, Guid>();

            HashSet<Guid> linkedCommentIds =
            [
                .. events.Where(value => value.RelatedEntityId.HasValue)                    .Select(value => value.RelatedEntityId!.Value)
            ];

            List<ReviewEvent> candidates =
            [
                .. events.Where(value =>                        !value.RelatedEntityId.HasValue &&                        value.EventType is ReviewEventType.Created or ReviewEventType.Updated)                    .OrderBy(value => value.EventType == ReviewEventType.Created)                    .ThenBy(value => value.OccurredAtUtc)
            ];

            foreach (ReviewCommentDisplayItem comment in comments.Where(value => !linkedCommentIds.Contains(value.Comment.Id)).OrderBy(value => value.Comment.CreatedAtUtc))
            {
                // Legacy audit rows have no RelatedEntityId. Time proximity provides the stable historical correlation.
                ReviewEvent? match = candidates.OrderBy(value => Math.Abs((value.OccurredAtUtc - comment.Comment.CreatedAtUtc).TotalSeconds)).ThenBy(value => value.EventType == ReviewEventType.Created).FirstOrDefault();

                if (match is null || Math.Abs((match.OccurredAtUtc - comment.Comment.CreatedAtUtc).TotalMinutes) > 5.0) continue;

                result.Add(match.Id, comment.Comment.Id);
                candidates.Remove(match);
            }

            return result;
        }

        private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> values)
        {
            target.Clear();
            foreach (T value in values) target.Add(value);
        }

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
            IEnumerable<ReviewThread> source = _activeFilters.Count == 0
                ? AllReviews
                : _activeFilters
                    .SelectMany(filter => filter switch
                    {
                        "ResponseRequired" => ResponseRequiredFromMe,
                        "Assigned" => AssignedToMe,
                        "Created" => CreatedByMe,
                        "Overdue" => OverdueResponses,
                        "Closed" => RecentlyClosed,
                        _ => []
                    })
                    .GroupBy(value => value.Id)
                    .Select(value => value.First());

            Replace(FilteredReviews, source);
        }

        private Task AssignAsync() => SelectedAssignee is null ? Task.CompletedTask : AssignToUserAsync(SelectedAssignee.UserId);

        private async Task AssignToUserAsync(int userId)
        {
            if (SelectedReview is not { } selected || userId <= 0 || selected.AssignedToUserId == userId) return;

            await ExecuteAsync(async token =>
            {
                ReviewThread updated = await _reviewService.AssignAsync(new AssignReviewRequest
                {
                    ThreadId = selected.Id,
                    ExpectedVersion = selected.Version,
                    AssignedToUserId = userId
                }, token);

                if (updated.AssignedToUserId != userId) throw new InvalidOperationException($"The review assignment was not persisted for user '{userId}'.");

                await LoadCoreAsync(updated.Id, token);
            });
        }

        private bool CanChangeState(ReviewState target) => !IsBusy && !IsPersistenceBusy && SelectedReview is { } review && (target switch
        {
            ReviewState.Open => review.State is ReviewState.Resolved or ReviewState.Closed,
            ReviewState.Resolved => review.State is ReviewState.Open or ReviewState.InProgress,
            ReviewState.Closed => review.State is ReviewState.Open or ReviewState.InProgress or ReviewState.Resolved,
            _ => false
        });

        private bool CanSendComment() => !IsBusy && !IsPersistenceBusy && SelectedReview is { State: not ReviewState.Closed } && !string.IsNullOrWhiteSpace(CommentText);

        private bool CanSetFollowing(bool include)
        {
            if (IsBusy || IsPersistenceBusy || SelectedReview is null) return false;

            ReviewParticipant? participant = GetCurrentParticipant();

            if (participant is null || participant.IncludeInMyReviews == include) return false;

            return include || !IsCurrentUserFollowingMandatory;
        }

        private async Task ChangeStateAsync(ReviewState state)
        {
            if (SelectedReview is not { } selected) return;

            await ExecuteAsync(async token =>
            {
                ReviewThread updated = await _reviewService.ChangeStateAsync(new ChangeReviewStateRequest
                {
                    ThreadId = selected.Id,
                    ExpectedVersion = selected.Version,
                    NewState = state
                }, token);

                await LoadCoreAsync(updated.Id, token);
            });
        }

        private ReviewTimelineItem CreateTimelineItem(ReviewEvent value, Guid? relatedEntityId)
        {
            string title = value.EventType switch
            {
                ReviewEventType.Created => GetLocalizedResource(nameof(Resources.Review_TimelineCreated)),
                ReviewEventType.CommentAdded => GetLocalizedResource(nameof(Resources.Review_TimelineCommentAdded)),
                ReviewEventType.AssigneeChanged => GetLocalizedResource(nameof(Resources.Review_TimelineAssigneeChanged)),
                ReviewEventType.PriorityChanged => GetLocalizedResource(nameof(Resources.Review_TimelinePriorityChanged)),
                ReviewEventType.ResponseRequested => GetLocalizedResource(nameof(Resources.Review_TimelineResponseRequested)),
                ReviewEventType.ResponseDueDateChanged => GetLocalizedResource(nameof(Resources.Review_TimelineDueDateChanged)),
                ReviewEventType.StateChanged => GetLocalizedResource(nameof(Resources.Review_TimelineStateChanged)),
                ReviewEventType.FollowingEnabled => GetLocalizedResource(nameof(Resources.Review_TimelineFollowingEnabled)),
                ReviewEventType.FollowingDisabled => GetLocalizedResource(nameof(Resources.Review_TimelineFollowingDisabled)),
                _ => GetLocalizedResource(nameof(Resources.Review_TimelineUpdated))
            };

            string description = value.EventType == ReviewEventType.AssigneeChanged ? $"{ResolveAuditUserDisplayName(value.PreviousValue)} → {ResolveAuditUserDisplayName(value.NewValue)}" : string.IsNullOrWhiteSpace(value.PreviousValue) && string.IsNullOrWhiteSpace(value.NewValue) ? string.Empty : $"{value.PreviousValue ?? "—"} → {value.NewValue ?? "—"}";

            return new ReviewTimelineItem(value.Id, value.EventType, title, description, ResolveUserDisplayName(value.ActorUserId), FormatDateTime(value.OccurredAtUtc), relatedEntityId, value.OccurredAtUtc);
        }

        private async Task ExecuteAsync(Func<CancellationToken, Task> operation)
        {
            if (IsBusy || IsPersistenceBusy) return;

            IsBusy = true;
            ErrorMessage = string.Empty;

            try
            {
                await operation(_applicationStopping);
            }
            catch (Exception exception)
            {
                ErrorMessage = exception.Message;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private string FormatDateTime(DateTime utcDateTime) => utcDateTime.ToLocalTime().ToString("g", _cultureService.CurrentCulture);

        private ReviewParticipant? GetCurrentParticipant() => SelectedReview?.Participants.FirstOrDefault(value => value.UserId == _currentUserId);

        private string GetLocalizedResource(string key) => Resources.ResourceManager.GetString(key, _cultureService.CurrentCulture) ?? throw new InvalidOperationException($"The review resource '{key}' is missing.");

        private async Task LoadAsync() => await ExecuteAsync(token => LoadCoreAsync(SelectedReview?.Id, token));

        private async Task LoadCoreAsync(Guid? selectedId, CancellationToken token)
        {
            _currentUserId = await _reviewService.GetCurrentUserIdAsync(token);

            ReviewWorkspace workspace = await _workspaceService.LoadForCurrentUserAsync(token);

            Replace(ActiveUsers, await _reviewService.GetActiveUsersAsync(token));

            Replace(AllReviews, workspace.All);
            Replace(ResponseRequiredFromMe, workspace.ResponseRequiredFromMe);
            Replace(AssignedToMe, workspace.AssignedToMe);
            Replace(CreatedByMe, workspace.CreatedByMe);
            Replace(OverdueResponses, workspace.OverdueResponses);
            Replace(RecentlyClosed, workspace.RecentlyClosed);

            ApplyFilters();

            SelectedReview = selectedId.HasValue ? FilteredReviews.FirstOrDefault(value => value.Id == selectedId.Value) ?? AllReviews.FirstOrDefault(value => value.Id == selectedId.Value) : FilteredReviews.FirstOrDefault();

            SynchronizeSelectedAssignee();
            RebuildCommentItems();

            await LoadTimelineAsync(token);
        }

        private async Task LoadTimelineAsync(CancellationToken cancellationToken)
        {
            _loadedTimelineEvents = [];
            _legacyCommentLinks.Clear();

            if (SelectedReview is null)
            {
                RebuildTimelineProjection();
                return;
            }

            _loadedTimelineEvents = await _reviewService.GetEventsAsync(SelectedReview.Id, cancellationToken);
            _legacyCommentLinks = MatchLegacyComments(_loadedTimelineEvents, CommentItems);

            RebuildTimelineProjection();

            if (SelectedCommentItem is null) return;

            SelectedTimelineItem = TimelineItems.FirstOrDefault(value => value.RelatedEntityId == SelectedCommentItem.Comment.Id);
        }

        private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
        {
            // Rebuild only presentation data. No review service call or persisted state change is required.
            RebuildCommentItems(preserveSelection: true);
            RebuildTimelineProjection();

            // Refresh presentation bindings without replacing reviews or changing the selected entity.
            CollectionViewSource.GetDefaultView(FilteredReviews)?.Refresh();
            RaisePropertyChanged(nameof(SelectedReview));
            RaisePropertyChanged(nameof(Title));
            RaisePropertyChanged(nameof(CreatedAtDisplayText));
            RaisePropertyChanged(nameof(AssigneeDisplayText));
            RaisePropertyChanged(nameof(CreatorDisplayText));
        }

        private bool IsPersistenceBusy => _persistenceState?.IsBusy == true;

        private void OnPersistenceStateChanged(object? sender, PersistenceOperationStateChangedEventArgs args)
        {
            // Only command availability changes; the draft and selected review must remain untouched.
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
            {
                _ = dispatcher.BeginInvoke(new Action(RaiseCommandStates));
                return;
            }

            RaiseCommandStates();
        }

        private void RaiseCommandStates()
        {
            RaisePropertyChanged(nameof(CanChangeCurrentUserFollowing));
            RefreshCommand.RaiseCanExecuteChanged();
            ActivateImagingCommand.RaiseCanExecuteChanged();
            AssignCommand.RaiseCanExecuteChanged();
            AssignToMeCommand.RaiseCanExecuteChanged();
            FollowCommand.RaiseCanExecuteChanged();
            UnfollowCommand.RaiseCanExecuteChanged();
            SendCommentCommand.RaiseCanExecuteChanged();
            ResolveCommand.RaiseCanExecuteChanged();
            CloseCommand.RaiseCanExecuteChanged();
            ReopenCommand.RaiseCanExecuteChanged();
            ToggleFollowingCommand.RaiseCanExecuteChanged();
        }

        private void RaiseFilterProperties()
        {
            RaisePropertyChanged(nameof(IsAllFilterActive));
            RaisePropertyChanged(nameof(IsResponseRequiredFilterActive));
            RaisePropertyChanged(nameof(IsAssignedFilterActive));
            RaisePropertyChanged(nameof(IsCreatedFilterActive));
            RaisePropertyChanged(nameof(IsOverdueFilterActive));
            RaisePropertyChanged(nameof(IsClosedFilterActive));
        }

        private void RaiseFollowingProperties()
        {
            RaisePropertyChanged(nameof(IsCurrentUserFollowing));
            RaisePropertyChanged(nameof(CanChangeCurrentUserFollowing));
            RaisePropertyChanged(nameof(IsCurrentUserFollowingMandatory));
            ToggleFollowingCommand.RaiseCanExecuteChanged();
        }

        private void RebuildCommentItems(bool preserveSelection = false)
        {
            Guid? selectedCommentId = preserveSelection ? SelectedCommentItem?.Comment.Id : null;

            _isSynchronizingTimelineSelection = true;

            try
            {
                CommentItems.Clear();
                SelectedCommentItem = null;

                if (SelectedReview is null) return;

                var users = ActiveUsers.ToDictionary(value => value.UserId);

                foreach (ReviewComment comment in SelectedReview.Comments)
                {
                    string author = users.TryGetValue(comment.AuthorUserId, out ReviewUserOption? user) ? user.DisplayName : GetLocalizedResource(nameof(Resources.Review_User)) + $" #{comment.AuthorUserId}";

                    CommentItems.Add(new ReviewCommentDisplayItem(comment, author, FormatDateTime(comment.CreatedAtUtc)));
                }

                if (selectedCommentId.HasValue)
                {
                    SelectedCommentItem = CommentItems.FirstOrDefault(value => value.Comment.Id == selectedCommentId.Value);
                }
            }
            finally
            {
                _isSynchronizingTimelineSelection = false;
            }
        }

        private void RebuildTimelineProjection()
        {
            Guid? selectedTimelineId = SelectedTimelineItem?.Id;

            IEnumerable<ReviewTimelineItem> items = _loadedTimelineEvents.OrderByDescending(value => value.OccurredAtUtc).ThenByDescending(value => value.Id).Select(value =>
                {
                    Guid? relatedEntityId = value.RelatedEntityId ?? (_legacyCommentLinks.TryGetValue(value.Id, out Guid commentId) ? commentId : null);

                    return CreateTimelineItem(value, relatedEntityId);
                });

            _isSynchronizingTimelineSelection = true;

            try
            {
                Replace(TimelineItems, items);

                SelectedTimelineItem = selectedTimelineId.HasValue
                    ? TimelineItems.FirstOrDefault(value => value.Id == selectedTimelineId.Value)
                    : null;
            }
            finally
            {
                _isSynchronizingTimelineSelection = false;
            }
        }

        private string ResolveAuditUserDisplayName(string? persistedUserId) => int.TryParse(persistedUserId, out int userId) ? ResolveUserDisplayName(userId) : GetLocalizedResource(nameof(Resources.Review_NotAssigned));

        private string ResolveUserDisplayName(int? userId) => userId.HasValue ? ActiveUsers.FirstOrDefault(value => value.UserId == userId.Value)?.DisplayName ?? $"{GetLocalizedResource(nameof(Resources.Review_User))} #{userId.Value}" : GetLocalizedResource(nameof(Resources.Review_NotAssigned));

        private async Task SelectedReviewChangedAsync(object? obj) => await ExecuteAsync(token => LoadTimelineAsync(token));

        private async Task SendCommentAsync()
        {
            if (SelectedReview is not { } selected) return;

            string text = CommentText;

            await ExecuteAsync(async token =>
            {
                ReviewThread updated = await _reviewService.AddCommentAsync(new AddReviewCommentRequest
                {
                    ThreadId = selected.Id,
                    ExpectedVersion = selected.Version,
                    Text = text
                }, token);

                CommentText = string.Empty;
                await LoadCoreAsync(updated.Id, token);
            });
        }

        private async Task SetFollowingAsync(bool include)
        {
            if (SelectedReview is not { } selected) return;

            await ExecuteAsync(async token =>
            {
                ReviewThread updated = await _reviewService.SetFollowingAsync(new SetReviewFollowingRequest
                {
                    ThreadId = selected.Id,
                    ExpectedVersion = selected.Version,
                    IncludeInMyReviews = include
                }, token);

                await LoadCoreAsync(updated.Id, token);
            });
        }

        private void SynchronizeCommentFromTimeline(ReviewTimelineItem? timelineItem)
        {
            if (_isSynchronizingTimelineSelection) return;

            Guid? relatedEntityId = timelineItem?.RelatedEntityId;
            if (!relatedEntityId.HasValue) return;

            _isSynchronizingTimelineSelection = true;

            try
            {
                SelectedCommentItem = CommentItems.FirstOrDefault(value =>
                    value.Comment.Id == relatedEntityId.Value);

                RaisePropertyChanged(nameof(SelectedCommentItem));
            }
            finally
            {
                _isSynchronizingTimelineSelection = false;
            }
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
                SelectedTimelineItem = TimelineItems.FirstOrDefault(value =>
                    value.RelatedEntityId == commentItem.Comment.Id);

                RaisePropertyChanged(nameof(SelectedTimelineItem));
            }
            finally
            {
                _isSynchronizingTimelineSelection = false;
            }
        }

        private void ToggleFilter(string? filter)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "All")
            {
                _activeFilters.Clear();
            }
            else if (!_activeFilters.Add(filter))
            {
                _activeFilters.Remove(filter);
            }

            ApplyFilters();
            RaiseFilterProperties();

            SelectedReview = FilteredReviews.FirstOrDefault();
        }

        public sealed record ReviewCommentDisplayItem(ReviewComment Comment, string AuthorDisplayName, string CreatedAtDisplayText);
    }
}