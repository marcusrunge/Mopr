using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using System.Windows;
using MirasResources = MarcusRunge.Mopr.Workbench.Services.Miras.Properties.Resources;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Administration.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Core;
using MarcusRunge.Mopr.Workbench.Core.Events;
using MarcusRunge.Mopr.Workbench.Modules.Miras.Properties;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.RepositoryAdministration;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.RepositoryRecovery;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.RepositoryRecovery;
using MarcusRunge.Mopr.Workbench.Services.Miras;
using MarcusRunge.Mopr.Workbench.Services.Miras.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Miras.Enums;
using MarcusRunge.Mopr.Workbench.Services.Miras.Models;
using System.Collections.ObjectModel;
using WpfApplication = System.Windows.Application;

namespace MarcusRunge.Mopr.Workbench.Modules.Miras.ViewModels
{
    /// <summary>
    /// Provides the protected MIRAS startup state, exposes structured integrity findings,
    /// and controls explicit repository recovery actions.
    /// </summary>
    public sealed class MirasActionRequiredViewModel : BindableBase, INavigationAware
    {
        private readonly IAdministrativeAuthorizationService _administrativeAuthorizationService;
        private readonly IApplication _application;
        private readonly IPersistenceOperationState? _persistenceState;
        private readonly IEventAggregator _eventAggregator;
        private readonly ILifetimeService _lifetimeService;
        private readonly IMiras _miras;
        private readonly IApplicationCultureService _cultureService;
        private readonly IRegionManager _regionManager;
        private readonly IRepositoryLocationAdministrationService _repositoryLocationAdministrationService;
        private readonly IRepositoryRecoveryActionService _repositoryRecoveryActionService;
        private readonly Dictionary<int, byte[]> _repositoryRowVersions = [];

        private DelegateCommand? _deferForSessionCommand, _recreateDirectoryCommand, _relocateCommand, _removeRepositoryCommand, _returnToAdministrationCommand, _retryCommand;
        private bool _isAdministrativeContext;
        private bool _isBusy;
        private bool _isInfrastructureRecoveryRequired = true;
        private CancellationTokenSource? _navigationCancellation;
        private string _repositoryPath = string.Empty;
        private MirasIssueItemViewModel? _selectedIssue;
        private string _statusMessage = string.Empty;
        private string? _statusResourceKey;

        /// <summary>
        /// Initializes a new instance of the <see cref="MirasActionRequiredViewModel"/> class.
        /// </summary>
        public MirasActionRequiredViewModel(IApplication application, IMiras miras, IAdministrativeAuthorizationService administrativeAuthorizationService, IEventAggregator eventAggregator, ILifetimeService lifetimeService, IRegionManager regionManager, IApplicationCultureService cultureService)
        {
            _application = application ?? throw new ArgumentNullException(nameof(application));
            _persistenceState = _application.PersistenceOperationState;
            if (_persistenceState is not null) WeakEventManager<IPersistenceOperationState, PersistenceOperationStateChangedEventArgs>.AddHandler(_persistenceState, nameof(IPersistenceOperationState.StateChanged), OnPersistenceStateChanged);
            _eventAggregator = eventAggregator ?? throw new ArgumentNullException(nameof(eventAggregator));
            _miras = miras ?? throw new ArgumentNullException(nameof(miras));
            _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
            WeakEventManager<IApplicationCultureService, ApplicationCultureChangedEventArgs>.AddHandler(_cultureService, nameof(IApplicationCultureService.CultureChanged), OnCultureChanged);
            _administrativeAuthorizationService = administrativeAuthorizationService ?? throw new ArgumentNullException(nameof(administrativeAuthorizationService));
            _lifetimeService = lifetimeService ?? throw new ArgumentNullException(nameof(lifetimeService));
            _regionManager = regionManager ?? throw new ArgumentNullException(nameof(regionManager));
            _repositoryLocationAdministrationService = _application.RepositoryAdministration ?? throw new InvalidOperationException("The repository-location administration service has not been initialized.");
            _repositoryRecoveryActionService = _application.RepositoryRecovery ?? throw new InvalidOperationException("The repository-recovery action service has not been initialized.");

            SelectRepositoryCommand = new DelegateCommand(SelectRepository, CanSelectRepository);
            RecoverCommand = new DelegateCommand(() => _ = RecoverAsync(), CanRecover);
        }

        public static string Description => Resources.MirasActionRequiredDescription;
        public static string Title => Resources.MirasActionRequiredTitle;
        public bool CanCorrectSelectedRepository => HasAdministrativeAuthorization && !IsBusy && !IsPersistenceBusy && SelectedIssue is { IssueType: MirasIssueType.RepositoryUnavailable, RepositoryLocationId: not null };
        public DelegateCommand DeferForSessionCommand => _deferForSessionCommand ??= new DelegateCommand(ExecuteDeferForSession, () => !IsBusy && SelectedIssue?.CanDeferForSession == true);
        public bool HasAdministrativeAuthorization => _administrativeAuthorizationService.IsElevatedAdministrator;
        public bool HasIssues => Issues.Count > 0;
        public bool HasSelectedIssue => SelectedIssue is not null;

        /// <summary>
        /// Gets a value indicating whether the view is being used from the administrative workflow.
        /// </summary>
        public bool IsAdministrativeContext
        {
            get => _isAdministrativeContext;
            private set
            {
                if (!SetProperty(ref _isAdministrativeContext, value)) return;
                RaisePropertyChanged(nameof(IsInfrastructureRecoveryVisible));
                _returnToAdministrationCommand?.RaiseCanExecuteChanged();
            }
        }

        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (!SetProperty(ref _isBusy, value)) return;

                SelectRepositoryCommand.RaiseCanExecuteChanged();
                RecoverCommand.RaiseCanExecuteChanged();
                _deferForSessionCommand?.RaiseCanExecuteChanged();
                RaiseRepositoryActionStates();
            }
        }

        public bool IsInfrastructureRecoveryVisible => !IsAdministrativeContext && _isInfrastructureRecoveryRequired;
        public ObservableCollection<MirasIssueItemViewModel> Issues { get; } = [];
        public string ProtectedStateFooter => GetLocalizedResource(HasAdministrativeAuthorization ? nameof(Resources.MirasActionRequiredFooter) : nameof(Resources.MirasActionRequiredAdministratorRequiredFooter));
        public DelegateCommand RecoverCommand { get; }
        public DelegateCommand RecreateDirectoryCommand => _recreateDirectoryCommand ??= new DelegateCommand(() => _ = ExecuteRepositoryActionAsync((issue, token) => _repositoryRecoveryActionService.RecreateDirectoryAsync(issue.RepositoryLocationId!.Value, issue.RepositoryPath, token)), () => CanCorrectSelectedRepository);
        public DelegateCommand RelocateCommand => _relocateCommand ??= new DelegateCommand(() => _ = RelocateAsync(), () => CanCorrectSelectedRepository && _application.DialogService?.FileDialogService is not null);

        public DelegateCommand RemoveRepositoryCommand => _removeRepositoryCommand ??= new DelegateCommand(() => _ = RemoveRepositoryAsync(), () => CanCorrectSelectedRepository && SelectedIssue?.IsRepositoryDefault == false);

        public string RepositoryPath
        {
            get => _repositoryPath;
            set
            {
                if (!SetProperty(ref _repositoryPath, value ?? string.Empty)) return;

                _statusResourceKey = null; StatusMessage = string.Empty;
                RecoverCommand.RaiseCanExecuteChanged();
            }
        }

        public DelegateCommand RetryCommand => _retryCommand ??= new DelegateCommand(() => _ = RetryAsync(), () => !IsBusy && !IsPersistenceBusy && _miras.Flow is not null);
        public DelegateCommand ReturnToAdministrationCommand => _returnToAdministrationCommand ??= new DelegateCommand(ExecuteReturnToAdministration, () => IsAdministrativeContext && !IsBusy);

        public MirasIssueItemViewModel? SelectedIssue
        {
            get => _selectedIssue;
            set
            {
                if (!SetProperty(ref _selectedIssue, value)) return;

                RaisePropertyChanged(nameof(HasSelectedIssue));
                RaiseRepositoryActionStates();
                _deferForSessionCommand?.RaiseCanExecuteChanged();
            }
        }

        public DelegateCommand SelectRepositoryCommand { get; }

        public string StatusMessage
        {
            get => _statusMessage;
            private set => SetProperty(ref _statusMessage, value);
        }

        /// <inheritdoc/>
        public bool IsNavigationTarget(NavigationContext navigationContext) => true;

        /// <inheritdoc/>
        public void OnNavigatedFrom(NavigationContext navigationContext)
        {
            _navigationCancellation?.Cancel();
            _navigationCancellation?.Dispose();
            _navigationCancellation = null;
        }

        /// <inheritdoc/>
        public void OnNavigatedTo(NavigationContext navigationContext)
        {
            _navigationCancellation?.Cancel();
            _navigationCancellation?.Dispose();
            _navigationCancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetimeService.ApplicationStopping);
            IsAdministrativeContext = navigationContext.Parameters.GetValue<bool>(NavigationParameterNames.MirasAdministrativeContext);

            RaisePropertyChanged(nameof(HasAdministrativeAuthorization));
            RaisePropertyChanged(nameof(ProtectedStateFooter));
            SelectRepositoryCommand.RaiseCanExecuteChanged();
            RecoverCommand.RaiseCanExecuteChanged();
            _deferForSessionCommand?.RaiseCanExecuteChanged();
            RaiseRepositoryActionStates();

            _ = LoadIssuesAsync(_navigationCancellation.Token);
        }

        private static string GetRecoveryStatusMessage(RepositoryInfrastructureRecoveryStatus status) => status switch
        {
            RepositoryInfrastructureRecoveryStatus.AdministrativeAuthorizationRequired => nameof(Resources.MirasActionRequiredAdministratorRequired),
            RepositoryInfrastructureRecoveryStatus.RepositoryValidationFailed => nameof(Resources.MirasActionRequiredRepositoryValidationFailed),
            RepositoryInfrastructureRecoveryStatus.RepositoryAlreadyConfigured => nameof(Resources.MirasActionRequiredRepositoryAlreadyConfigured),
            RepositoryInfrastructureRecoveryStatus.PersistenceUnavailable => nameof(Resources.MirasActionRequiredPersistenceUnavailable),
            RepositoryInfrastructureRecoveryStatus.Failed => nameof(Resources.MirasActionRequiredRecoveryFailed),
            RepositoryInfrastructureRecoveryStatus.NotStarted or RepositoryInfrastructureRecoveryStatus.Completed or _ => nameof(Resources.MirasActionRequiredRecoveryFailed)
        };

        private static string GetRepositoryActionStatusMessage(RepositoryRecoveryActionStatus status) => status switch
        {
            RepositoryRecoveryActionStatus.Conflict => nameof(Resources.MirasActionRequiredCorrectionConflict),
            RepositoryRecoveryActionStatus.DefaultRepository => nameof(Resources.MirasActionRequiredRemoveDefaultRepository),
            RepositoryRecoveryActionStatus.InUse => nameof(Resources.MirasActionRequiredRemoveInUse),
            RepositoryRecoveryActionStatus.DuplicatePath => nameof(Resources.MirasActionRequiredDuplicatePath),
            RepositoryRecoveryActionStatus.ValidationFailed => nameof(Resources.MirasActionRequiredRepositoryValidationFailed),
            RepositoryRecoveryActionStatus.NotFound => nameof(Resources.MirasActionRequiredRepositoryNotFound),
            RepositoryRecoveryActionStatus.Unauthorized => nameof(Resources.MirasActionRequiredAdministratorRequired),
            RepositoryRecoveryActionStatus.Failed or _ => nameof(Resources.MirasActionRequiredCorrectionFailed)
        };

        private bool CanRecover() => HasAdministrativeAuthorization && IsInfrastructureRecoveryVisible && !IsBusy && !IsPersistenceBusy && !string.IsNullOrWhiteSpace(RepositoryPath) && _miras.RepositoryInfrastructureRecovery is not null && _miras.Flow is not null;

        private bool CanSelectRepository() => HasAdministrativeAuthorization && IsInfrastructureRecoveryVisible && !IsBusy && !IsPersistenceBusy && _application.DialogService?.FileDialogService is not null;

        private async Task CompleteSuccessfulVerificationAsync(string statusMessage, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Administrative verification must remain inside the administration workflow.
            // Only the protected startup workflow may release the imaging workbench directly.
            if (IsAdministrativeContext)
            {
                await LoadIssuesAsync(cancellationToken).ConfigureAwait(true);
                _statusResourceKey = null; StatusMessage = statusMessage;
                return;
            }

            await NavigateAsync(NavigationNames.Imaging, cancellationToken).ConfigureAwait(true);
        }

        private void ExecuteDeferForSession()
        {
            var selectedIssue = SelectedIssue;
            var result = _miras.Flow?.LastResult;

            if (selectedIssue is null || result is null) return;

            var issue = result.Issues.SingleOrDefault(item => item.Id == selectedIssue.Id);
            if (issue is null || !issue.CanDeferForSession) return;

            issue.DeferForSession();
            Issues.Remove(selectedIssue);
            SelectedIssue = Issues.FirstOrDefault();
            SetLocalizedStatus(nameof(Resources.MirasActionRequiredDeferredForSession));
            RaiseIssueState();

            // The composition root owns protected startup navigation. Publishing the
            // release request reuses the same observed navigation pipeline as normal
            // startup instead of creating a second module-local transition path.
            if (!IsAdministrativeContext && MirasImagingReleasePolicy.CanOpenImaging(result)) _eventAggregator.GetEvent<MirasSessionReleaseRequestedEvent>().Publish();
        }

        private async Task ExecuteRepositoryActionAsync(Func<MirasIssueItemViewModel, CancellationToken, Task<RepositoryRecoveryActionResult>> action)
        {
            if (IsBusy || IsPersistenceBusy || !CanCorrectSelectedRepository) return;
            ArgumentNullException.ThrowIfNull(action);

            var issue = SelectedIssue;

            if (issue is null)
            {
                return;
            }

            var cancellationToken = _navigationCancellation?.Token ?? _lifetimeService.ApplicationStopping;

            try
            {
                IsBusy = true;
                SetLocalizedStatus(nameof(Resources.MirasActionRequiredCorrectionRunning));

                var result = await action(issue, cancellationToken).ConfigureAwait(true);

                if (!result.IsSuccess)
                {
                    SetLocalizedStatus(GetRepositoryActionStatusMessage(result.Status));
                    return;
                }

                await RetryCoreAsync(cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch
            {
                SetLocalizedStatus(nameof(Resources.MirasActionRequiredCorrectionFailed));
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void ExecuteReturnToAdministration()
        {
            var parameters = new NavigationParameters { { SetupNavigation.OperatingModeParameter, SetupOperatingMode.Administration } };
            _regionManager.RequestNavigate(RegionNames.ContentRegion, NavigationNames.Setup, parameters);
        }

        private byte[] GetRepositoryRowVersion(int repositoryLocationId)
        {
            if (!_repositoryRowVersions.TryGetValue(repositoryLocationId, out var rowVersion) || rowVersion.Length == 0)
            {
                throw new InvalidOperationException($"Repository location '{repositoryLocationId}' does not have an available concurrency token.");
            }

            return [.. rowVersion];
        }

        private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
        {
            // Only reproject visible findings; never restart MIRAS or execute recovery actions.
            var selectedId = SelectedIssue?.Id;
            var source = Issues.ToArray();
            Issues.Clear();
            foreach (var issue in source) Issues.Add(LocalizeIssue(issue));
            SelectedIssue = selectedId.HasValue ? Issues.FirstOrDefault(issue => issue.Id == selectedId.Value) : null;
            RaisePropertyChanged(nameof(ProtectedStateFooter));
            if (_statusResourceKey is not null) StatusMessage = GetLocalizedResource(_statusResourceKey);
        }

        private void SetLocalizedStatus(string resourceKey)
        {
            _statusResourceKey = resourceKey;
            StatusMessage = GetLocalizedResource(resourceKey);
        }

        private string GetLocalizedResource(string key) => Resources.ResourceManager.GetString(key, _cultureService.CurrentCulture) ?? throw new InvalidOperationException($"The MIRAS resource '{key}' is missing.");

        private MirasIssueItemViewModel LocalizeIssue(MirasIssueItemViewModel issue)
        {
            // A technical failure can carry a diagnostic description that must not be replaced.
            if (issue.Id == Guid.Empty) return issue;
            var title = MirasResources.ResourceManager.GetString($"MirasIssueType_{issue.IssueType}", _cultureService.CurrentCulture) ?? issue.Title;
            var description = MirasResources.ResourceManager.GetString($"MirasIssue_{issue.IssueType}_Description", _cultureService.CurrentCulture) ?? issue.Description;
            var repositoryName = issue.IsRepositoryNameFallback ? GetLocalizedResource(nameof(Resources.MirasActionRequiredUnknownRepository)) : issue.RepositoryName;
            return new MirasIssueItemViewModel(issue.Id, issue.IssueType, issue.IssueState, issue.RecommendedAction, title, description, issue.CanDeferForSession, issue.RepositoryLocationId, repositoryName, issue.RepositoryPath, issue.IsRepositoryEnabled, issue.IsRepositoryDefault) { IsRepositoryNameFallback = issue.IsRepositoryNameFallback };
        }

        private async Task LoadIssuesAsync(CancellationToken cancellationToken)
        {
            try
            {
                IsBusy = true;
                Issues.Clear();
                SelectedIssue = null;
                _repositoryRowVersions.Clear();

                var result = _miras.Flow?.LastResult;
                SetInfrastructureRecoveryRequired(result is null || !result.HasIssues);

                if (result is null)
                {
                    SetLocalizedStatus(nameof(Resources.MirasActionRequiredResultUnavailable));
                    RaiseIssueState();
                    return;
                }

                // Findings must remain visible to every user. Administrative repository metadata is optional
                // enrichment and must never gate the protected startup explanation.
                var repositories = HasAdministrativeAuthorization ? await _repositoryLocationAdministrationService.GetAllAsync(cancellationToken).ConfigureAwait(true) : [];
                var repositoriesById = repositories.ToDictionary(repository => repository.Id);
                var messagesByIssueId = result.Messages.GroupBy(message => message.IssueId).ToDictionary(group => group.Key, group => group.First());

                foreach (var repository in repositories)
                {
                    _repositoryRowVersions[repository.Id] = [.. repository.RowVersion];
                }

                foreach (var issue in result.Issues)
                {
                    repositoriesById.TryGetValue(issue.RepositoryLocationId ?? 0, out var repository);
                    messagesByIssueId.TryGetValue(issue.Id, out var message);

                    var repositoryPath = repository?.RootPath ?? (!string.IsNullOrWhiteSpace(issue.ExpectedFilePath) ? issue.ExpectedFilePath : issue.ActualFilePath);

                    Issues.Add(LocalizeIssue(new MirasIssueItemViewModel(issue.Id, issue.IssueType, issue.IssueState, issue.RecommendedAction, message?.Title ?? issue.IssueType.ToString(), message?.Description ?? GetLocalizedResource(nameof(Resources.MirasActionRequiredIssueDescriptionUnavailable)), issue.CanDeferForSession, issue.RepositoryLocationId, repository?.Name ?? string.Empty, repositoryPath ?? string.Empty, repository?.IsEnabled, repository?.IsDefault) { IsRepositoryNameFallback = repository is null }));
                }

                SelectedIssue = Issues.FirstOrDefault();
                if (HasIssues) { _statusResourceKey = null; StatusMessage = string.Empty; }
                else SetLocalizedStatus(HasAdministrativeAuthorization ? nameof(Resources.MirasActionRequiredSelectRepositoryNotice) : nameof(Resources.MirasActionRequiredAdministratorRequired));

                RaiseIssueState();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch
            {
                SetLocalizedStatus(nameof(Resources.MirasActionRequiredIssueLoadFailed));
                RaiseIssueState();
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task NavigateAsync(string navigationTarget, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var cancellationRegistration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
            var dispatcher = WpfApplication.Current?.Dispatcher ?? throw new InvalidOperationException("The WPF application dispatcher is not available.");

            await dispatcher.InvokeAsync(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                _regionManager.RequestNavigate(RegionNames.ContentRegion, navigationTarget, result =>
                {
                    if (result.Success)
                    {
                        completion.TrySetResult();
                        return;
                    }

                    var exception = result.Exception ?? new InvalidOperationException($"Navigation to '{navigationTarget}' was not completed.");
                    completion.TrySetException(new InvalidOperationException($"Navigation to '{navigationTarget}' in region '{RegionNames.ContentRegion}' failed.", exception));
                });
            });

            await completion.Task.ConfigureAwait(false);
        }

        private void RaiseIssueState()
        {
            RaisePropertyChanged(nameof(HasIssues));
            RaisePropertyChanged(nameof(IsInfrastructureRecoveryVisible));
            SelectRepositoryCommand.RaiseCanExecuteChanged();
            RecoverCommand.RaiseCanExecuteChanged();
            RaiseRepositoryActionStates();
        }

        private bool IsPersistenceBusy => _persistenceState?.IsBusy == true;

        private void OnPersistenceStateChanged(object? sender, PersistenceOperationStateChangedEventArgs args)
        {
            // Persistence can complete on a worker thread; Prism commands are refreshed on the UI dispatcher.
            var dispatcher = WpfApplication.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
            {
                _ = dispatcher.BeginInvoke(new Action(RaisePersistenceCommandStates));
                return;
            }

            RaisePersistenceCommandStates();
        }

        private void RaisePersistenceCommandStates()
        {
            SelectRepositoryCommand.RaiseCanExecuteChanged();
            RecoverCommand.RaiseCanExecuteChanged();
            RaiseRepositoryActionStates();
        }

        private void RaiseRepositoryActionStates()
        {
            RaisePropertyChanged(nameof(CanCorrectSelectedRepository));
            _recreateDirectoryCommand?.RaiseCanExecuteChanged();
            _relocateCommand?.RaiseCanExecuteChanged();
            _removeRepositoryCommand?.RaiseCanExecuteChanged();
            _retryCommand?.RaiseCanExecuteChanged();
        }

        private async Task RecoverAsync()
        {
            if (!CanRecover()) return;
            var cancellationToken = _navigationCancellation?.Token ?? _lifetimeService.ApplicationStopping;
            var recoveryService = _miras.RepositoryInfrastructureRecovery;
            var flow = _miras.Flow;

            if (recoveryService is null || flow is null)
            {
                SetLocalizedStatus(nameof(Resources.MirasActionRequiredRecoveryUnavailable));
                return;
            }

            IsBusy = true;
            SetLocalizedStatus(nameof(Resources.MirasActionRequiredRecoveryRunning));

            try
            {
                var recoveryResult = await recoveryService.RecoverAsync(new RepositoryInfrastructureRecoveryRequest(RepositoryPath), cancellationToken).ConfigureAwait(false);

                cancellationToken.ThrowIfCancellationRequested();

                if (!recoveryResult.IsSuccessful)
                {
                    SetLocalizedStatus(GetRecoveryStatusMessage(recoveryResult.Status));
                    return;
                }

                SetLocalizedStatus(nameof(Resources.MirasActionRequiredVerificationRunning));

                /*
                 * Infrastructure recovery is intentionally narrow. A complete MIRAS
                 * assessment remains authoritative for releasing the imaging workbench.
                 */
                var verificationResult = await flow.StartAsync(cancellationToken).ConfigureAwait(false);

                cancellationToken.ThrowIfCancellationRequested();

                if (!MirasImagingReleasePolicy.CanOpenImaging(verificationResult))
                {
                    SetLocalizedStatus(nameof(Resources.MirasActionRequiredVerificationFailed));
                    await LoadIssuesAsync(cancellationToken).ConfigureAwait(true);
                    return;
                }

                await CompleteSuccessfulVerificationAsync(Resources.MirasActionRequiredRecoveryCompleted, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch
            {
                SetLocalizedStatus(nameof(Resources.MirasActionRequiredRecoveryFailed));
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task RelocateAsync()
        {
            if (IsBusy || IsPersistenceBusy || !CanCorrectSelectedRepository) return;
            var issue = SelectedIssue;
            var fileDialogService = _application.DialogService?.FileDialogService;

            if (issue?.RepositoryLocationId is not int repositoryLocationId || fileDialogService is null)
            {
                return;
            }

            var selectedPath = fileDialogService.SelectFolder(Resources.MirasActionRequiredRelocateFolderDialogTitle, null);

            if (string.IsNullOrWhiteSpace(selectedPath))
            {
                return;
            }

            var rowVersion = GetRepositoryRowVersion(repositoryLocationId);

            await ExecuteRepositoryActionAsync((selectedIssue, token) =>
                _repositoryRecoveryActionService.RelocateAsync(
                    repositoryLocationId,
                    selectedIssue.RepositoryName,
                    selectedPath,
                    selectedIssue.IsRepositoryEnabled == true,
                    selectedIssue.IsRepositoryDefault == true,
                    rowVersion,
                    token)).ConfigureAwait(true);
        }

        private async Task RemoveRepositoryAsync()
        {
            if (IsBusy || IsPersistenceBusy || !CanCorrectSelectedRepository) return;
            var issue = SelectedIssue;

            if (issue?.RepositoryLocationId is not int repositoryLocationId)
            {
                return;
            }

            var rowVersion = GetRepositoryRowVersion(repositoryLocationId);

            await ExecuteRepositoryActionAsync((_, token) => _repositoryRecoveryActionService.RemoveAsync(repositoryLocationId, rowVersion, token)).ConfigureAwait(true);
        }

        private async Task RetryAsync()
        {
            if (IsBusy || IsPersistenceBusy) return;
            var cancellationToken = _navigationCancellation?.Token ?? _lifetimeService.ApplicationStopping;

            try
            {
                IsBusy = true;
                await RetryCoreAsync(cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch
            {
                SetLocalizedStatus(nameof(Resources.MirasActionRequiredVerificationFailed));
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task RetryCoreAsync(CancellationToken cancellationToken)
        {
            var flow = _miras.Flow ?? throw new InvalidOperationException("The MIRAS flow is unavailable.");

            SetLocalizedStatus(nameof(Resources.MirasActionRequiredVerificationRunning));

            var result = await flow.StartAsync(cancellationToken).ConfigureAwait(true);

            cancellationToken.ThrowIfCancellationRequested();

            if (MirasImagingReleasePolicy.CanOpenImaging(result))
            {
                await CompleteSuccessfulVerificationAsync(Resources.MirasActionRequiredRecoveryCompleted, cancellationToken).ConfigureAwait(true);
                return;
            }

            await LoadIssuesAsync(cancellationToken).ConfigureAwait(true);
            SetLocalizedStatus(nameof(Resources.MirasActionRequiredVerificationFailed));
        }

        private void SelectRepository()
        {
            var fileDialogService = _application.DialogService?.FileDialogService;

            if (fileDialogService is null)
            {
                SetLocalizedStatus(nameof(Resources.MirasActionRequiredRecoveryUnavailable));
                return;
            }

            var initialDirectory = string.IsNullOrWhiteSpace(RepositoryPath) ? null : RepositoryPath;
            var selectedPath = fileDialogService.SelectFolder(Resources.MirasActionRequiredFolderDialogTitle, initialDirectory);

            if (!string.IsNullOrWhiteSpace(selectedPath))
            {
                RepositoryPath = selectedPath;
            }
        }

        private void SetInfrastructureRecoveryRequired(bool value)
        {
            if (_isInfrastructureRecoveryRequired == value) return;

            _isInfrastructureRecoveryRequired = value;
            RaisePropertyChanged(nameof(IsInfrastructureRecoveryVisible));
        }
    }
}