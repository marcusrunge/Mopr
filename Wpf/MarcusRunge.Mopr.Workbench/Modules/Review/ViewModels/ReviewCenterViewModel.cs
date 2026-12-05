using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Modules.Review.Properties;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using System.Collections.ObjectModel;

namespace MarcusRunge.Mopr.Workbench.Modules.Review.ViewModels
{
    public sealed class ReviewCenterViewModel(IReview review, ILifetimeService lifetimeService) : BindableBase
    {
        private readonly CancellationToken _applicationStopping = (lifetimeService ?? throw new ArgumentNullException(nameof(lifetimeService))).ApplicationStopping;
        private readonly IReviewService _reviewService = review?.ReviewService ?? throw new InvalidOperationException("The review service is not available.");
        private readonly IReviewWorkspaceService _workspaceService = review.WorkspaceService ?? throw new InvalidOperationException("The review workspace service is not available.");
        private readonly HashSet<string> _activeFilters = [];
        private DelegateCommand? _closeCommand, _refreshCommand, _reopenCommand, _resolveCommand, _sendCommentCommand;
        private DelegateCommand<string?>? _toggleFilterCommand;
        private string _commentText = string.Empty, _errorMessage = string.Empty;
        private bool _isBusy;
        private ReviewThread? _selectedReview;

        public ObservableCollection<ReviewThread> AllReviews { get; } = [];
        public ObservableCollection<ReviewThread> AssignedToMe { get; } = [];
        public ObservableCollection<ReviewThread> CreatedByMe { get; } = [];
        public ObservableCollection<ReviewThread> FilteredReviews { get; } = [];
        public ObservableCollection<ReviewThread> OverdueResponses { get; } = [];
        public ObservableCollection<ReviewThread> RecentlyClosed { get; } = [];
        public ObservableCollection<ReviewThread> ResponseRequiredFromMe { get; } = [];
        public DelegateCommand CloseCommand => _closeCommand ??= new DelegateCommand(async () => await ChangeStateAsync(ReviewState.Closed), () => CanChangeState(ReviewState.Closed));
        public DelegateCommand RefreshCommand => _refreshCommand ??= new DelegateCommand(async () => await LoadAsync(), () => !IsBusy);
        public DelegateCommand ReopenCommand => _reopenCommand ??= new DelegateCommand(async () => await ChangeStateAsync(ReviewState.Open), () => CanChangeState(ReviewState.Open));
        public DelegateCommand ResolveCommand => _resolveCommand ??= new DelegateCommand(async () => await ChangeStateAsync(ReviewState.Resolved), () => CanChangeState(ReviewState.Resolved));
        public DelegateCommand SendCommentCommand => _sendCommentCommand ??= new DelegateCommand(async () => await SendCommentAsync(), CanSendComment);
        public DelegateCommand<string?> ToggleFilterCommand => _toggleFilterCommand ??= new DelegateCommand<string?>(ToggleFilter);
        public string Title => Resources.ReviewCenter_Title;
        public bool IsAllFilterActive => _activeFilters.Count == 0;
        public bool IsResponseRequiredFilterActive => _activeFilters.Contains("ResponseRequired");
        public bool IsAssignedFilterActive => _activeFilters.Contains("Assigned");
        public bool IsCreatedFilterActive => _activeFilters.Contains("Created");
        public bool IsOverdueFilterActive => _activeFilters.Contains("Overdue");
        public bool IsClosedFilterActive => _activeFilters.Contains("Closed");
        public string CommentText { get => _commentText; set { if (SetProperty(ref _commentText, value ?? string.Empty)) SendCommentCommand.RaiseCanExecuteChanged(); } }
        public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
        public bool IsBusy { get => _isBusy; private set { if (SetProperty(ref _isBusy, value)) RaiseCommandStates(); } }
        public ReviewThread? SelectedReview { get => _selectedReview; set { if (SetProperty(ref _selectedReview, value)) RaiseCommandStates(); } }

        public async void SetRequestedReview(Guid? reviewThreadId) => await ExecuteAsync(token => LoadCoreAsync(token, reviewThreadId));

        private bool CanChangeState(ReviewState target) => !IsBusy && SelectedReview is { } review && (target switch
        {
            ReviewState.Open => review.State is ReviewState.Resolved or ReviewState.Closed,
            ReviewState.Resolved => review.State is ReviewState.Open or ReviewState.InProgress,
            ReviewState.Closed => review.State is ReviewState.Open or ReviewState.InProgress or ReviewState.Resolved,
            _ => false
        });

        private bool CanSendComment() => !IsBusy && SelectedReview is { State: not ReviewState.Closed } && !string.IsNullOrWhiteSpace(CommentText);

        private async Task ChangeStateAsync(ReviewState state)
        {
            if (SelectedReview is not { } selected) return;
            await ExecuteAsync(async token => { ReviewThread updated = await _reviewService.ChangeStateAsync(new ChangeReviewStateRequest { ThreadId = selected.Id, ExpectedVersion = selected.Version, NewState = state }, token); await LoadCoreAsync(token, updated.Id); });
        }

        private async Task LoadAsync() => await ExecuteAsync(token => LoadCoreAsync(token, SelectedReview?.Id));

        private async Task LoadCoreAsync(CancellationToken token, Guid? selectedId)
        {
            ReviewWorkspace workspace = await _workspaceService.LoadForCurrentUserAsync(token);
            Replace(AllReviews, workspace.All); Replace(ResponseRequiredFromMe, workspace.ResponseRequiredFromMe); Replace(AssignedToMe, workspace.AssignedToMe); Replace(CreatedByMe, workspace.CreatedByMe); Replace(OverdueResponses, workspace.OverdueResponses); Replace(RecentlyClosed, workspace.RecentlyClosed);
            ApplyFilters();
            SelectedReview = selectedId.HasValue ? FilteredReviews.FirstOrDefault(value => value.Id == selectedId.Value) ?? AllReviews.FirstOrDefault(value => value.Id == selectedId.Value) : FilteredReviews.FirstOrDefault();
        }

        private void ToggleFilter(string? filter)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "All") _activeFilters.Clear();
            else if (!_activeFilters.Add(filter)) _activeFilters.Remove(filter);
            ApplyFilters();
            RaiseFilterProperties();
            SelectedReview = FilteredReviews.FirstOrDefault();
        }

        private void ApplyFilters()
        {
            IEnumerable<ReviewThread> source = _activeFilters.Count == 0 ? AllReviews : _activeFilters.SelectMany(filter => filter switch { "ResponseRequired" => ResponseRequiredFromMe, "Assigned" => AssignedToMe, "Created" => CreatedByMe, "Overdue" => OverdueResponses, "Closed" => RecentlyClosed, _ => [] }).GroupBy(value => value.Id).Select(value => value.First());
            Replace(FilteredReviews, source);
        }

        private async Task SendCommentAsync()
        {
            if (SelectedReview is not { } selected) return;
            string text = CommentText;
            await ExecuteAsync(async token => { ReviewThread updated = await _reviewService.AddCommentAsync(new AddReviewCommentRequest { ThreadId = selected.Id, ExpectedVersion = selected.Version, Text = text }, token); CommentText = string.Empty; await LoadCoreAsync(token, updated.Id); });
        }

        private async Task ExecuteAsync(Func<CancellationToken, Task> operation) { if (IsBusy) return; IsBusy = true; ErrorMessage = string.Empty; try { await operation(_applicationStopping); } catch (Exception exception) { ErrorMessage = exception.Message; } finally { IsBusy = false; } }
        private void RaiseCommandStates() { RefreshCommand.RaiseCanExecuteChanged(); SendCommentCommand.RaiseCanExecuteChanged(); ResolveCommand.RaiseCanExecuteChanged(); CloseCommand.RaiseCanExecuteChanged(); ReopenCommand.RaiseCanExecuteChanged(); }
        private void RaiseFilterProperties() { RaisePropertyChanged(nameof(IsAllFilterActive)); RaisePropertyChanged(nameof(IsResponseRequiredFilterActive)); RaisePropertyChanged(nameof(IsAssignedFilterActive)); RaisePropertyChanged(nameof(IsCreatedFilterActive)); RaisePropertyChanged(nameof(IsOverdueFilterActive)); RaisePropertyChanged(nameof(IsClosedFilterActive)); }
        private static void Replace(ObservableCollection<ReviewThread> target, IEnumerable<ReviewThread> values) { target.Clear(); foreach (ReviewThread value in values) target.Add(value); }
    }
}
