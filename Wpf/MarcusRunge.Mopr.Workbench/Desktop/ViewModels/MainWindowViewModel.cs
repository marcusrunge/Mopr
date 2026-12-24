using MarcusRunge.Mopr.Workbench.Contracts;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Administration.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Identity.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Core;
using MarcusRunge.Mopr.Workbench.Core.Events;
using MarcusRunge.Mopr.Workbench.Core.Mvvm;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Models;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Modules.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Properties;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using Prism.Commands;
using Prism.Dialogs;
using Prism.Events;
using Prism.Navigation;
using Prism.Navigation.Regions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WpfApplication = System.Windows.Application;

namespace MarcusRunge.Mopr.Workbench.ViewModels
{
    /// <summary>
    /// Provides application-wide shell state and navigation.
    /// </summary>
    public sealed class MainWindowViewModel : ViewModelBase, IWindowClosingGuard
    {
        private readonly IAdministrativeAuthorizationService _administrativeAuthorizationService;
        private readonly IApplication _application;
        private readonly IApplicationCultureService _applicationCultureService;
        private readonly CancellationToken _applicationStopping;
        private readonly ICurrentUserContext? _currentUserContext;
        private readonly Prism.Dialogs.IDialogService _dialogService;
        private readonly IEventAggregator _eventAggregator;
        private readonly SubscriptionToken _globalStatusSubscription;
        private readonly IImagingSessionService _imagingSessionService;
        private readonly SubscriptionToken _localizedStatusSubscription;
        private readonly IRegionManager _regionManager;
        private readonly IReviewService _reviewService;
        private readonly IReviewWindowService _reviewWindowService;
        private readonly IReviewWorkspaceService _reviewWorkspaceService;
        private Guid _activeProgressOperationId;
        private CancellationTokenSource? _progressVisibilityDelayCancellation;
        private bool _progressOperationActive;
        private bool _progressViewDestroyed;
        private DelegateCommand<ApplicationCultureOption>? _changeCultureCommand;
        private DelegateCommand? _closeNavigationMenuCommand;
        private string _currentUserDetails = string.Empty;
        private string _currentUserDisplayName = string.Empty;
        private int _globalProgressProcessed;
        private SubscriptionToken? _globalProgressSubscription;
        private int _globalProgressTotal;
        private string? _globalStatusResourceKey;
        private System.Resources.ResourceManager? _globalStatusResourceManager;
        private SubscriptionToken? _moduleLocalizedStatusSubscription;
        private string _globalStatusText = string.Empty;
        private bool _hasCurrentUser;
        private bool _hasGlobalProgress;
        private bool _isNavigationMenuOpen;
        private DelegateCommand? _openAdministrationCommand;
        private DelegateCommand? _openReviewsCommand;
        private int _reviewActionCount;
        private int _reviewOverdueCount;
        private string _title = Resources.MainWindowTitle;
        private DelegateCommand? _toggleNavigationMenuCommand;

        /// <summary>
        /// Initializes a new instance of the <see cref="MainWindowViewModel"/> class.
        /// </summary>
        /// <param name="application">The application service facade.</param>
        /// <param name="core">The core service facade.</param>
        /// <param name="lifetimeService">The application lifetime service.</param>
        /// <param name="administrativeAuthorizationService">The administrative authorization service.</param>
        /// <param name="regionManager">The Prism region manager.</param>
        /// <param name="dialogService">The Prism dialog service.</param>
        /// <param name="eventAggregator">The Prism event aggregator.</param>
        /// <param name="review">The review service facade.</param>
        /// <param name="reviewWindowService">The review tool-window service.</param>
        public MainWindowViewModel(
            IApplication application,
            IApplicationCultureService applicationCultureService,
            ICore core,
            ILifetimeService lifetimeService,
            IAdministrativeAuthorizationService administrativeAuthorizationService,
            IRegionManager regionManager,
            Prism.Dialogs.IDialogService dialogService,
            IEventAggregator eventAggregator,
            IReview review,
            IReviewWindowService reviewWindowService)
        {
            ArgumentNullException.ThrowIfNull(application);
            ArgumentNullException.ThrowIfNull(applicationCultureService);
            ArgumentNullException.ThrowIfNull(core);
            ArgumentNullException.ThrowIfNull(lifetimeService);
            ArgumentNullException.ThrowIfNull(administrativeAuthorizationService);
            ArgumentNullException.ThrowIfNull(regionManager);
            ArgumentNullException.ThrowIfNull(dialogService);
            ArgumentNullException.ThrowIfNull(eventAggregator);
            ArgumentNullException.ThrowIfNull(review);
            ArgumentNullException.ThrowIfNull(reviewWindowService);

            _application = application;
            _applicationCultureService = applicationCultureService;
            _applicationCultureService.CultureChanged += OnApplicationCultureChanged;
            _eventAggregator = eventAggregator;
            _administrativeAuthorizationService = administrativeAuthorizationService;
            _dialogService = dialogService;
            _imagingSessionService = core.ImagingService?.ImagingSessionService
                ?? throw new InvalidOperationException("The imaging session service is not available.");
            _applicationStopping = lifetimeService.ApplicationStopping;
            _currentUserContext = application.IdentityService?.CurrentUserContext;
            _regionManager = regionManager;
            _reviewWindowService = reviewWindowService;
            _reviewService = review.ReviewService
                ?? throw new InvalidOperationException("The review service is not available.");
            _reviewWorkspaceService = review.WorkspaceService
                ?? throw new InvalidOperationException("The review workspace service is not available.");
            _reviewService.ReviewChanged += OnReviewChanged;

            _globalStatusSubscription = eventAggregator.GetEvent<GlobalStatusChangedEvent>().Subscribe(OnGlobalStatusChanged, ThreadOption.PublisherThread);
            _localizedStatusSubscription = eventAggregator.GetEvent<GlobalLocalizedStatusChangedEvent>().Subscribe(OnGlobalLocalizedStatusChanged, ThreadOption.PublisherThread);
            _moduleLocalizedStatusSubscription = eventAggregator.GetEvent<GlobalModuleLocalizedStatusChangedEvent>().Subscribe(OnGlobalModuleLocalizedStatusChanged, ThreadOption.PublisherThread);
            _globalProgressSubscription = eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Subscribe(OnGlobalOperationProgressChanged, ThreadOption.PublisherThread);

            if (_currentUserContext is null)
            {
                return;
            }

            // Subscribe before reading the initial snapshot so a sign-in occurring
            // during shell construction cannot be missed.
            _currentUserContext.CurrentUserChanged += OnCurrentUserChanged;

            _ = LoadCurrentUserAsync(_applicationStopping);
            _ = RefreshReviewStatusAsync();
        }

        public bool CanOpenAdministration => HasCurrentUser && _administrativeAuthorizationService.IsElevatedAdministrator;

        public DelegateCommand<ApplicationCultureOption> ChangeCultureCommand => _changeCultureCommand ??= new DelegateCommand<ApplicationCultureOption>(ExecuteChangeCulture, CanChangeCulture);

        public DelegateCommand CloseNavigationMenuCommand => _closeNavigationMenuCommand ??= new DelegateCommand(() => IsNavigationMenuOpen = false);

        public ApplicationCultureOption CurrentCulture => SupportedCultures.First(option => string.Equals(option.CultureName, _applicationCultureService.CurrentCulture.Name, StringComparison.OrdinalIgnoreCase));

        public string CurrentUserDetails
        {
            get => _currentUserDetails;
            private set => SetProperty(ref _currentUserDetails, value);
        }

        public string CurrentUserDisplayName
        {
            get => _currentUserDisplayName;
            private set => SetProperty(ref _currentUserDisplayName, value);
        }

        public double GlobalProgressPercentage => _globalProgressTotal <= 0 ? 0d : 100d * Math.Clamp(_globalProgressProcessed, 0, _globalProgressTotal) / _globalProgressTotal;

        public string GlobalStatusText
        {
            get => _globalStatusText;
            private set
            {
                if (SetProperty(ref _globalStatusText, value))
                {
                    RaisePropertyChanged(nameof(HasGlobalStatusText));
                }
            }
        }

        public bool HasCurrentUser
        {
            get => _hasCurrentUser;
            private set => SetProperty(ref _hasCurrentUser, value);
        }

        public bool HasGlobalProgress
        {
            get => _hasGlobalProgress;
            private set => SetProperty(ref _hasGlobalProgress, value);
        }

        public bool HasGlobalStatusText => !string.IsNullOrWhiteSpace(GlobalStatusText);

        public bool IsGlobalProgressIndeterminate => _globalProgressTotal <= 0;

        public bool IsNavigationMenuOpen
        {
            get => _isNavigationMenuOpen;
            set => SetProperty(ref _isNavigationMenuOpen, value);
        }

        public static string NavigationAdministrationText => Resources.ShellNavigationAdministration;
        public static string NavigationCloseText => Resources.ShellNavigationClose;
        public static string NavigationMenuText => Resources.ShellNavigationMenu;
        public DelegateCommand OpenAdministrationCommand => _openAdministrationCommand ??= new DelegateCommand(ExecuteOpenAdministration, () => CanOpenAdministration);
        public DelegateCommand OpenReviewsCommand => _openReviewsCommand ??= new DelegateCommand(() => _reviewWindowService.Show());

        public int ReviewActionCount
        {
            get => _reviewActionCount;
            private set => SetProperty(ref _reviewActionCount, value);
        }

        public int ReviewOverdueCount
        {
            get => _reviewOverdueCount;
            private set => SetProperty(ref _reviewOverdueCount, value);
        }

        public string ReviewStatusText
        {
            get
            {
                string reviewCountText = ReviewActionCount == 1 ? GetShellResource(nameof(Resources.ShellReviewCountSingular)) : string.Format(_applicationCultureService.CurrentCulture, GetShellResource(nameof(Resources.ShellReviewCountPlural)), ReviewActionCount);
                return ReviewOverdueCount > 0 ? string.Format(_applicationCultureService.CurrentCulture, GetShellResource(nameof(Resources.ShellReviewCountWithOverdue)), reviewCountText, ReviewOverdueCount) : reviewCountText;
            }
        }

        public IReadOnlyList<ApplicationCultureOption> SupportedCultures => _applicationCultureService.SupportedCultures;

        public string Title
        {
            get => _title;
            set => SetProperty(ref _title, value);
        }

        public DelegateCommand ToggleNavigationMenuCommand => _toggleNavigationMenuCommand ??= new DelegateCommand(() => IsNavigationMenuOpen = !IsNavigationMenuOpen);

        /// <inheritdoc/>
        public async Task<bool> CanCloseWindowAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_imagingSessionService.HasUnsavedChanges)
            {
                return true;
            }

            var completionSource =
                new TaskCompletionSource<UnsavedChangesDecision>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            _dialogService.ShowDialog("UnsavedChangesDialogView", result =>
            {
                UnsavedChangesDecision decision = result.Parameters.TryGetValue(UnsavedChangesDialogViewModel.DecisionParameterName, out UnsavedChangesDecision selectedDecision) ? selectedDecision : UnsavedChangesDecision.Cancel;

                completionSource.TrySetResult(decision);
            });

            UnsavedChangesDecision decision =
                await completionSource.Task.WaitAsync(cancellationToken);

            if (decision == UnsavedChangesDecision.Cancel)
            {
                return false;
            }

            if (decision == UnsavedChangesDecision.Discard)
            {
                _imagingSessionService.DiscardChangesAndClear();
                return true;
            }

            try
            {
                await (_application.ImagingSession ?? throw new InvalidOperationException("The imaging session application service is not available.")).SaveAsync(cancellationToken);

                return !_imagingSessionService.HasUnsavedChanges;
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception exception)
            {
                _application.ReportException(exception);
                return false;
            }
        }

        /// <inheritdoc/>
        public override void Destroy()
        {
            _progressViewDestroyed = true;
            _progressOperationActive = false;
            CancelProgressVisibilityDelay();
            HasGlobalProgress = false;
            _applicationCultureService.CultureChanged -= OnApplicationCultureChanged;
            _currentUserContext?.CurrentUserChanged -= OnCurrentUserChanged;
            _reviewService.ReviewChanged -= OnReviewChanged;

            _eventAggregator.GetEvent<GlobalStatusChangedEvent>().Unsubscribe(_globalStatusSubscription);
            _eventAggregator.GetEvent<GlobalLocalizedStatusChangedEvent>().Unsubscribe(_localizedStatusSubscription);
            if (_moduleLocalizedStatusSubscription is not null) _eventAggregator.GetEvent<GlobalModuleLocalizedStatusChangedEvent>().Unsubscribe(_moduleLocalizedStatusSubscription);
            if (_globalProgressSubscription is not null) _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Unsubscribe(_globalProgressSubscription);

            base.Destroy();
        }

        private void ApplyCurrentUser(CurrentUser? currentUser)
        {
            CurrentUser? activeUser = currentUser is { Id: > 0, IsActive: true } ? currentUser : null;

            CurrentUserDisplayName = activeUser?.DisplayName ?? string.Empty;

            CurrentUserDetails = activeUser is null ? string.Empty : $"{activeUser.ShortName} · {activeUser.LoginName}";

            HasCurrentUser = activeUser is not null;

            RaisePropertyChanged(nameof(CanOpenAdministration));
            _openAdministrationCommand?.RaiseCanExecuteChanged();
        }

        private void ApplyReviewStatus(int actionCount, int overdueCount)
        {
            ReviewActionCount = actionCount;
            ReviewOverdueCount = overdueCount;

            RaisePropertyChanged(nameof(ReviewStatusText));
        }

        private bool CanChangeCulture(ApplicationCultureOption? option) => option is not null && !string.Equals(option.CultureName, _applicationCultureService.CurrentCulture.Name, StringComparison.OrdinalIgnoreCase);

        private void DispatchCurrentUser(CurrentUser? currentUser)
        {
            var dispatcher = WpfApplication.Current?.Dispatcher;

            if (dispatcher is null || dispatcher.CheckAccess())
            {
                ApplyCurrentUser(currentUser);
                return;
            }

            _ = dispatcher.InvokeAsync(
                () => ApplyCurrentUser(currentUser));
        }

        private void DispatchReviewStatus(
            int actionCount,
            int overdueCount)
        {
            var dispatcher = WpfApplication.Current?.Dispatcher;

            if (dispatcher is null || dispatcher.CheckAccess())
            {
                ApplyReviewStatus(actionCount, overdueCount);
                return;
            }

            _ = dispatcher.InvokeAsync(() => ApplyReviewStatus(actionCount, overdueCount));
        }

        private async void ExecuteChangeCulture(ApplicationCultureOption? option)
        {
            if (option is null) return;
            try
            {
                await _applicationCultureService.ChangeCultureAsync(option.CultureName, _applicationStopping);
            }
            catch (OperationCanceledException) when (_applicationStopping.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _application.ReportException(exception);
            }
        }

        private void ExecuteOpenAdministration()
        {
            // Menu visibility is only a usability feature. The Setup target performs
            // an independent authorization check for every Administration request.
            _administrativeAuthorizationService.DemandElevatedAdministrator();

            var parameters = new NavigationParameters
            {
                {
                    SetupNavigation.OperatingModeParameter,
                    SetupOperatingMode.Administration.ToString()
                }
            };

            IsNavigationMenuOpen = false;

            _regionManager.RequestNavigate(RegionNames.ContentRegion, NavigationNames.Setup, parameters);
        }

        private string GetShellResource(string key) => Resources.ResourceManager.GetString(key, _applicationCultureService.CurrentCulture) ?? throw new InvalidOperationException($"Missing shell resource: {key}.");

        private async Task LoadCurrentUserAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                CurrentUser? currentUser = await _currentUserContext!.GetCurrentUserAsync(cancellationToken).ConfigureAwait(false);

                DispatchCurrentUser(currentUser);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Application shutdown does not require a final shell update.
            }
        }

        private void OnApplicationCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
        {
            Title = GetShellResource(nameof(Resources.MainWindowTitle));
            RaisePropertyChanged(nameof(CurrentCulture));
            RaisePropertyChanged(nameof(NavigationAdministrationText));
            RaisePropertyChanged(nameof(NavigationCloseText));
            RaisePropertyChanged(nameof(NavigationMenuText));
            RaisePropertyChanged(nameof(ReviewStatusText));
            if (_globalStatusResourceKey is not null) RefreshLocalizedStatus();
            _changeCultureCommand?.RaiseCanExecuteChanged();
        }

        private void OnCurrentUserChanged(CurrentUser? currentUser)
        {
            DispatchCurrentUser(currentUser);

            // Personal review counters must be refreshed whenever the persistent
            // MOPR user changes so the shell never shows another user's work queue.
            _ = RefreshReviewStatusAsync();
        }

        private void OnGlobalLocalizedStatusChanged(string resourceKey)
        {
            _globalStatusResourceKey = resourceKey;
            _globalStatusResourceManager = Services.Core.Properties.Resources.ResourceManager;
            RefreshLocalizedStatus();
        }

        private void CancelProgressVisibilityDelay()
        {
            // The delay owns disposal of its CTS after cancellation has been observed.
            var cancellation = _progressVisibilityDelayCancellation;
            _progressVisibilityDelayCancellation = null;
            cancellation?.Cancel();
        }

        private async Task ShowProgressAfterDelayAsync(Guid operationId, CancellationTokenSource cancellation)
        {
            try
            {
                // Delay only the visual indicator, never the operation or its command guards.
                await Task.Delay(300, cancellation.Token);
                var dispatcher = WpfApplication.Current?.Dispatcher;
                if (dispatcher is not null && !dispatcher.CheckAccess())
                {
                    await dispatcher.InvokeAsync(() => ShowProgressIfStillActive(operationId, cancellation));
                }
                else
                {
                    ShowProgressIfStillActive(operationId, cancellation);
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // Short operations should never flash a progress indicator.
            }
            finally
            {
                cancellation.Dispose();
            }
        }

        private void ShowProgressIfStillActive(Guid operationId, CancellationTokenSource cancellation)
        {
            if (_progressViewDestroyed || !_progressOperationActive || _activeProgressOperationId != operationId ||
                !ReferenceEquals(_progressVisibilityDelayCancellation, cancellation) || cancellation.IsCancellationRequested) return;

            _progressVisibilityDelayCancellation = null;
            HasGlobalProgress = true;
        }

        private void OnGlobalOperationProgressChanged(GlobalOperationProgress progress)
        {
            var dispatcher = WpfApplication.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
            {
                _ = dispatcher.BeginInvoke(new Action(() => OnGlobalOperationProgressChanged(progress)));
                return;
            }

            if (_progressViewDestroyed) return;

            if (!progress.IsActive)
            {
                if (_activeProgressOperationId != progress.OperationId) return;
                _progressOperationActive = false;
                CancelProgressVisibilityDelay();
                HasGlobalProgress = false;
                return;
            }

            if (!_progressOperationActive || _activeProgressOperationId != progress.OperationId)
            {
                CancelProgressVisibilityDelay();
                HasGlobalProgress = false;
                _activeProgressOperationId = progress.OperationId;
                _progressOperationActive = true;
                var cancellation = new CancellationTokenSource();
                _progressVisibilityDelayCancellation = cancellation;
                _ = ShowProgressAfterDelayAsync(progress.OperationId, cancellation);
            }

            _globalProgressProcessed = progress.Processed;
            _globalProgressTotal = progress.Total;
            RaisePropertyChanged(nameof(IsGlobalProgressIndeterminate));
            RaisePropertyChanged(nameof(GlobalProgressPercentage));
        }

        private void OnGlobalModuleLocalizedStatusChanged(GlobalModuleLocalizedStatus status)
        {
            _globalStatusResourceKey = status.ResourceKey;
            _globalStatusResourceManager = status.ResourceManager;
            RefreshLocalizedStatus();
        }

        private void OnGlobalStatusChanged(string statusText)
        {
            _globalStatusResourceKey = null;
            _globalStatusResourceManager = null;
            GlobalStatusText = statusText;
        }

        private void OnReviewChanged() => _ = RefreshReviewStatusAsync();

        private void RefreshLocalizedStatus()
        {
            if (_globalStatusResourceKey is null || _globalStatusResourceManager is null) return;
            GlobalStatusText = _globalStatusResourceManager.GetString(_globalStatusResourceKey, _applicationCultureService.CurrentCulture) ?? throw new InvalidOperationException($"The global status resource '{_globalStatusResourceKey}' is missing.");
        }

        private async Task RefreshReviewStatusAsync()
        {
            try
            {
                var workspace = await _reviewWorkspaceService.LoadForCurrentUserAsync(_applicationStopping).ConfigureAwait(false);

                int personalActiveReviewCount = workspace.MyReviews.Select(value => value.Id).Distinct().Count();
                DispatchReviewStatus(personalActiveReviewCount, workspace.OverdueResponses.Count);
            }
            catch (OperationCanceledException)
                when (_applicationStopping.IsCancellationRequested)
            {
                // Application shutdown does not require a final review status update.
            }
            catch (Exception exception)
            {
                // Review status is supplemental shell information. A refresh failure
                // must not prevent the user from continuing to work in MOPR.
                _application.ReportException(exception);
                DispatchReviewStatus(0, 0);
            }
        }
    }
}