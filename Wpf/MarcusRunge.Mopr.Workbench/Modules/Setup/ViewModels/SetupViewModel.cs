using MarcusRunge.Mopr.Workbench.Contracts.Application.Configuration.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Configuration.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Core;
using MarcusRunge.Mopr.Workbench.Core.Events;
using MarcusRunge.Mopr.Workbench.Modules.Setup.Properties;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Repository.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Repository.Models;
using Prism.Commands;
using Prism.Events;
using Prism.Mvvm;
using Prism.Navigation.Regions;
using System;
using System.Windows;
using System.Threading;

namespace MarcusRunge.Mopr.Workbench.Modules.Setup.ViewModels
{
    /// <summary>
    /// Coordinates the machine-wide MOPR setup workflow.
    /// </summary>
    /// <remarks>
    /// Initializes a new instance of the <see cref="SetupViewModel"/> class.
    /// </remarks>
    public sealed class SetupViewModel(IMachineConfigurationService configurationService, IRepository repository, ISetupCompletionService setupCompletionService, IApplication application, IEventAggregator eventAggregator, IRegionManager regionManager, IApplicationCultureService cultureService) : BindableBase, INavigationAware, IConfirmNavigationRequest
    {
        private const int CompletionStep = 4;
        private const int DatabaseStep = 1;
        private const string DefaultLocalDbConnectionString = @"Server=(localdb)\MSSQLLocalDB;Database=MoprDb;Integrated Security=True;TrustServerCertificate=True;MultipleActiveResultSets=True;";
        private const int RepositoryStep = 2;
        private const int VerificationStep = 3;

        private bool _cultureSubscribed;
        private readonly IApplicationCultureService _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
        private readonly IApplication _application = application ?? throw new ArgumentNullException(nameof(application));
        private readonly IMachineConfigurationService _configurationService = configurationService ?? throw new ArgumentNullException(nameof(configurationService));
        private readonly IEventAggregator _eventAggregator = eventAggregator ?? throw new ArgumentNullException(nameof(eventAggregator));
        private readonly IRegionManager _regionManager = regionManager ?? throw new ArgumentNullException(nameof(regionManager));
        private readonly IRepositoryLocationValidationService _repositoryLocationValidationService = (repository ?? throw new ArgumentNullException(nameof(repository))).LocationValidation ?? throw new InvalidOperationException("The repository-location validation service has not been initialized.");
        private readonly ISetupCompletionService _setupCompletionService = setupCompletionService ?? throw new ArgumentNullException(nameof(setupCompletionService));

        private IApplicationConfiguration? _applicationConfiguration;
        private DelegateCommand? _backCommand;
        private DelegateCommand? _cancelSetupCompletionCommand;
        private DelegateCommand? _completeSetupCommand;
        private string _completionStatusText = string.Empty;
        private string? _completionStatusResourceKey;
        private string _connectionString = string.Empty;
        private DelegateCommand? _continueCommand;
        private int _currentStep = DatabaseStep;
        private string _databaseStatusText = string.Empty;
        private string? _databaseStatusResourceKey;
        private CancellationTokenSource? _databaseTestCancellation;
        private bool _isAdministrationMode;
        private bool _isAdministrationAccessDenied;
        private bool _isCompletingSetup;
        private bool? _isDatabaseConnectionSuccessful;
        private bool _isLoading;
        private bool? _isRepositoryLocationValid;
        private bool _isSetupComplete;
        private bool _isTestingDatabase;
        private bool _isValidatingRepositoryLocation;
        private string _repositoryLocationPath = string.Empty;
        private string _repositoryStatusText = string.Empty;
        private string? _repositoryStatusResourceKey;
        private CancellationTokenSource? _repositoryValidationCancellation;
        private DelegateCommand? _returnToImagingCommand;
        private DelegateCommand? _selectRepositoryLocationCommand;
        private CancellationTokenSource? _setupCompletionCancellation;
        private DelegateCommand? _testDatabaseConnectionCommand;
        private DelegateCommand? _useLocalDatabaseCommand;
        private DelegateCommand? _validateRepositoryLocationCommand;
        public DelegateCommand BackCommand => _backCommand ??= new DelegateCommand(ExecuteBack, CanExecuteBack);

        public DelegateCommand CancelSetupCompletionCommand => _cancelSetupCompletionCommand ??= new DelegateCommand(ExecuteCancelSetupCompletion, CanExecuteCancelSetupCompletion);

        public bool CanContinueFromDatabase => IsDatabaseConnectionSuccessful == true && !IsLoading && !IsTestingDatabase && !IsCompletingSetup;

        public bool CanContinueFromRepository => IsRepositoryLocationValid == true && !IsLoading && !IsValidatingRepositoryLocation && !IsCompletingSetup;

        public bool CanModify => _configurationService.CanModify;

        public DelegateCommand CompleteSetupCommand => _completeSetupCommand ??= new DelegateCommand(ExecuteCompleteSetup, CanExecuteCompleteSetup);

        public string CompletionStatusText
        {
            get => _completionStatusText;
            private set
            {
                // Keep the resource identity independent of the rendered status text.
                _completionStatusResourceKey = string.IsNullOrEmpty(value) ? null : _completionStatusResourceKey;
                SetProperty(ref _completionStatusText, value);
            }
        }

        public string ConnectionString
        {
            get => _connectionString;
            set
            {
                if (!SetProperty(ref _connectionString, value))
                {
                    return;
                }

                IsDatabaseConnectionSuccessful = null;
                DatabaseStatusText = string.Empty;
                CompletionStatusText = string.Empty;
                RaiseCommandStates();
            }
        }

        public DelegateCommand ContinueCommand => _continueCommand ??= new DelegateCommand(ExecuteContinue, CanExecuteContinue);

        public int CurrentStep
        {
            get => _currentStep;
            private set
            {
                if (!SetProperty(ref _currentStep, value))
                {
                    return;
                }

                RaisePropertyChanged(nameof(IsCompletionStep));
                RaisePropertyChanged(nameof(IsDatabaseStep));
                RaisePropertyChanged(nameof(IsRepositoryStep));
                RaisePropertyChanged(nameof(IsVerificationStep));
                RaiseCommandStates();
            }
        }

        public string DatabaseStatusText
        {
            get => _databaseStatusText;
            private set
            {
                // Keep the resource identity independent of the rendered status text.
                _databaseStatusResourceKey = string.IsNullOrEmpty(value) ? null : _databaseStatusResourceKey;
                SetProperty(ref _databaseStatusText, value);
            }
        }

        public bool IsAdministrationAccessDenied
        {
            get => _isAdministrationAccessDenied;
            private set => SetProperty(ref _isAdministrationAccessDenied, value);
        }

        public bool IsAdministrationMode
        {
            get => _isAdministrationMode;
            private set
            {
                if (!SetProperty(ref _isAdministrationMode, value))
                {
                    return;
                }
                RaisePropertyChanged(nameof(IsInitialSetupMode));
                _returnToImagingCommand?.RaiseCanExecuteChanged();
            }
        }

        public bool IsInitialSetupMode => !IsAdministrationMode;

        public bool IsCompletingSetup
        {
            get => _isCompletingSetup;
            private set
            {
                if (!SetProperty(ref _isCompletingSetup, value))
                {
                    return;
                }

                RaisePropertyChanged(nameof(IsSetupInteractionEnabled));
                RaiseCommandStates();
            }
        }

        public bool IsCompletionStep => CurrentStep == CompletionStep;

        public bool? IsDatabaseConnectionSuccessful
        {
            get => _isDatabaseConnectionSuccessful;
            private set
            {
                if (SetProperty(ref _isDatabaseConnectionSuccessful, value))
                {
                    RaiseCommandStates();
                }
            }
        }

        public bool IsDatabaseStep => CurrentStep == DatabaseStep;

        public bool IsLoading
        {
            get => _isLoading;
            private set
            {
                if (!SetProperty(ref _isLoading, value))
                {
                    return;
                }

                RaisePropertyChanged(nameof(IsSetupInteractionEnabled));
                RaiseCommandStates();
            }
        }

        public bool? IsRepositoryLocationValid
        {
            get => _isRepositoryLocationValid;
            private set
            {
                if (SetProperty(ref _isRepositoryLocationValid, value))
                {
                    RaiseCommandStates();
                }
            }
        }

        public bool IsRepositoryStep => CurrentStep == RepositoryStep;

        public bool IsSetupComplete
        {
            get => _isSetupComplete;
            private set => SetProperty(ref _isSetupComplete, value);
        }

        public bool IsSetupInteractionEnabled => !IsLoading && !IsCompletingSetup;

        public bool IsTestingDatabase
        {
            get => _isTestingDatabase;
            private set
            {
                if (SetProperty(ref _isTestingDatabase, value))
                {
                    RaiseCommandStates();
                }
            }
        }

        public bool IsValidatingRepositoryLocation
        {
            get => _isValidatingRepositoryLocation;
            private set
            {
                if (SetProperty(ref _isValidatingRepositoryLocation, value))
                {
                    RaiseCommandStates();
                }
            }
        }

        public bool IsVerificationStep => CurrentStep == VerificationStep;

        public string RepositoryLocationPath
        {
            get => _repositoryLocationPath;
            set
            {
                if (!SetProperty(ref _repositoryLocationPath, value))
                {
                    return;
                }

                IsRepositoryLocationValid = null;
                RepositoryStatusText = string.Empty;
                CompletionStatusText = string.Empty;
                RaiseCommandStates();
            }
        }

        public string RepositoryStatusText
        {
            get => _repositoryStatusText;
            private set
            {
                // Keep the resource identity independent of the rendered status text.
                _repositoryStatusResourceKey = string.IsNullOrEmpty(value) ? null : _repositoryStatusResourceKey;
                SetProperty(ref _repositoryStatusText, value);
            }
        }

        public DelegateCommand ReturnToImagingCommand => _returnToImagingCommand ??= new DelegateCommand(ExecuteReturnToImaging, () => IsAdministrationMode && !IsCompletingSetup);
        public DelegateCommand SelectRepositoryLocationCommand => _selectRepositoryLocationCommand ??= new DelegateCommand(ExecuteSelectRepositoryLocation, CanSelectRepositoryLocation);

        public DelegateCommand TestDatabaseConnectionCommand => _testDatabaseConnectionCommand ??= new DelegateCommand(ExecuteTestDatabaseConnection, CanTestDatabaseConnection);

        public DelegateCommand UseLocalDatabaseCommand => _useLocalDatabaseCommand ??= new DelegateCommand(ExecuteUseLocalDatabase, CanUseLocalDatabase);

        public DelegateCommand ValidateRepositoryLocationCommand => _validateRepositoryLocationCommand ??= new DelegateCommand(ExecuteValidateRepositoryLocation, CanValidateRepositoryLocation);

        /// <inheritdoc/>
        public void ConfirmNavigationRequest(NavigationContext navigationContext, Action<bool> continuationCallback)
        {
            ArgumentNullException.ThrowIfNull(continuationCallback);

            // Navigation remains blocked until the protected transition and
            // any required compensation have completed.
            continuationCallback(!IsCompletingSetup);
        }

        /// <inheritdoc/>
        public bool IsNavigationTarget(NavigationContext navigationContext) => true;

        /// <inheritdoc/>
        public void OnNavigatedFrom(NavigationContext navigationContext)
        {
            CancelAndDispose(ref _databaseTestCancellation);
            CancelAndDispose(ref _repositoryValidationCancellation);
            CancelAndDispose(ref _setupCompletionCancellation);
        }

        /// <inheritdoc/>
        public async void OnNavigatedTo(NavigationContext navigationContext)
        {
            if (!_cultureSubscribed)
            {
                WeakEventManager<IApplicationCultureService, ApplicationCultureChangedEventArgs>.AddHandler(_cultureService, nameof(IApplicationCultureService.CultureChanged), OnCultureChanged);
                _cultureSubscribed = true;
            }
            var requestedMode = navigationContext?.Parameters.GetValue<string>(SetupNavigation.OperatingModeParameter);
            var hasExplicitMode = !string.IsNullOrWhiteSpace(requestedMode);
            var operatingMode = SetupOperatingMode.InitialSetup;
            var isValidMode = !hasExplicitMode || Enum.TryParse(requestedMode, ignoreCase: false, out operatingMode);
            IsAdministrationMode = isValidMode && hasExplicitMode && operatingMode == SetupOperatingMode.Administration;
            IsAdministrationAccessDenied = !isValidMode || IsAdministrationMode && !CanModify;
            var requestedAdministrationSection = navigationContext?.Parameters.GetValue<string>(SetupNavigation.AdministrationSectionParameter);

            // A direct route request must not expose administrative state when the
            // effective Windows token is not authorized by the existing service.
            if (IsAdministrationAccessDenied)
            {
                _applicationConfiguration = null;
                IsLoading = false;
                return;
            }

            // Section selection is published only after the administration route has
            // passed the existing authorization boundary. Invalid values are ignored
            // by the administration view model and cannot reveal hidden state.
            if (IsAdministrationMode && !string.IsNullOrWhiteSpace(requestedAdministrationSection)) _eventAggregator.GetEvent<AdministrationSectionRequestedEvent>().Publish(requestedAdministrationSection);

            try
            {
                IsLoading = true;
                CompletionStatusText = string.Empty;
                DatabaseStatusText = string.Empty;
                IsDatabaseConnectionSuccessful = null;
                RepositoryStatusText = string.Empty;
                IsRepositoryLocationValid = null;

                var configuration = await _configurationService.LoadAsync().ConfigureAwait(true);

                _applicationConfiguration = configuration;
                ConnectionString = configuration.Database.ConnectionString;
                IsSetupComplete = configuration.IsSetupComplete;
                RaisePropertyChanged(nameof(CanModify));
            }
            catch (OperationCanceledException)
            {
                _applicationConfiguration = null;
                SetDatabaseStatus(nameof(Resources.Setup_ConfigurationLoadCanceled));
            }
            catch
            {
                // Technical details remain outside the user-facing setup state.
                _applicationConfiguration = null;
                SetDatabaseStatus(nameof(Resources.Setup_ConfigurationLoadFailed));
            }
            finally
            {
                IsLoading = false;
            }
        }

        private static void CancelAndDispose(ref CancellationTokenSource? cancellation)
        {
            if (cancellation is null)
            {
                return;
            }

            cancellation.Cancel();
            cancellation.Dispose();
            cancellation = null;
        }

        private static void CompleteOperation(ref CancellationTokenSource? field, CancellationTokenSource operationCancellation)
        {
            if (!ReferenceEquals(field, operationCancellation))
            {
                return;
            }

            operationCancellation.Dispose();
            field = null;
        }

        private void ApplyRepositoryValidationResult(RepositoryLocationValidationResult result)
        {
            if (result.IsValid)
            {
                RepositoryLocationPath = result.NormalizedPath ?? RepositoryLocationPath;
                IsRepositoryLocationValid = true;
                SetRepositoryStatus(nameof(Resources.Setup_RepositoryValidationSuccessful));
                return;
            }

            IsRepositoryLocationValid = false;
            SetRepositoryStatus(!result.Exists
                ? nameof(Resources.Setup_RepositoryDirectoryMissing)
                : !result.IsReadable
                    ? nameof(Resources.Setup_RepositoryDirectoryNotReadable)
                    : !result.IsWritable
                        ? nameof(Resources.Setup_RepositoryDirectoryNotWritable)
                        : nameof(Resources.Setup_RepositoryValidationFailed));
        }

        private void ApplySetupCompletionResult(SetupCompletionResult result)
        {
            SetCompletionStatus(result.Status switch
            {
                SetupCompletionStatus.Completed => nameof(Resources.Setup_CompletionSuccessful),
                SetupCompletionStatus.DatabaseValidationFailed => nameof(Resources.Setup_CompletionDatabaseValidationFailed),
                SetupCompletionStatus.RepositoryValidationFailed => nameof(Resources.Setup_CompletionRepositoryValidationFailed),
                SetupCompletionStatus.Canceled => nameof(Resources.Setup_CompletionCanceled),
                SetupCompletionStatus.FailedAndRollbackFailed => nameof(Resources.Setup_CompletionRollbackFailed),
                _ => nameof(Resources.Setup_CompletionFailed)
            });

            if (result.IsSuccessful)
            {
                IsSetupComplete = true;
            }
        }

        private bool CanExecuteBack() => CurrentStep > DatabaseStep && !IsLoading && !IsTestingDatabase && !IsValidatingRepositoryLocation && !IsCompletingSetup;

        private bool CanExecuteCancelSetupCompletion() => IsCompletingSetup && _setupCompletionCancellation is not null && !_setupCompletionCancellation.IsCancellationRequested;

        private bool CanExecuteCompleteSetup() => CanModify && IsCompletionStep && !IsLoading && !IsTestingDatabase && !IsValidatingRepositoryLocation && !IsCompletingSetup && IsDatabaseConnectionSuccessful == true && IsRepositoryLocationValid == true && _applicationConfiguration is not null && !string.IsNullOrWhiteSpace(ConnectionString) && !string.IsNullOrWhiteSpace(RepositoryLocationPath);

        private bool CanExecuteContinue() => !IsCompletingSetup && (IsDatabaseStep ? CanContinueFromDatabase : IsRepositoryStep ? CanContinueFromRepository : IsVerificationStep);

        private bool CanSelectRepositoryLocation() => CanModify && IsRepositoryStep && !IsLoading && !IsValidatingRepositoryLocation && !IsCompletingSetup;

        private bool CanTestDatabaseConnection() => CanModify && IsDatabaseStep && !IsLoading && !IsTestingDatabase && !IsCompletingSetup && !string.IsNullOrWhiteSpace(ConnectionString);

        private bool CanUseLocalDatabase() => CanModify && IsDatabaseStep && !IsLoading && !IsTestingDatabase && !IsCompletingSetup;

        private bool CanValidateRepositoryLocation() => CanModify && IsRepositoryStep && !IsLoading && !IsValidatingRepositoryLocation && !IsCompletingSetup && !string.IsNullOrWhiteSpace(RepositoryLocationPath);

        private SetupApplicationConfiguration CreateCompletionConfiguration()
        {
            var source = _applicationConfiguration ?? throw new InvalidOperationException("The machine-wide setup configuration has not been loaded.");

            // The loaded configuration may still contain the database value that
            // existed before the currently entered connection string was validated.
            return new SetupApplicationConfiguration(new SetupDatabaseConfiguration(ConnectionString), source.Repository, source.Security, source.SetupVersion);
        }

        private void ExecuteBack()
        {
            CompletionStatusText = string.Empty;

            if (IsCompletionStep)
            {
                CurrentStep = VerificationStep;
            }
            else if (IsVerificationStep)
            {
                CurrentStep = RepositoryStep;
            }
            else if (IsRepositoryStep)
            {
                CurrentStep = DatabaseStep;
            }
        }

        private void ExecuteCancelSetupCompletion()
        {
            if (_setupCompletionCancellation is null || _setupCompletionCancellation.IsCancellationRequested)
            {
                return;
            }

            SetCompletionStatus(nameof(Resources.Setup_CompletionCancellationRequested));
            _setupCompletionCancellation.Cancel();
            RaiseCommandStates();
        }

        private async void ExecuteCompleteSetup()
        {
            if (_applicationConfiguration is null)
            {
                SetCompletionStatus(nameof(Resources.Setup_CompletionFailed));
                return;
            }

            CancelAndDispose(ref _setupCompletionCancellation);

            var operationCancellation = new CancellationTokenSource();
            _setupCompletionCancellation = operationCancellation;
            var setupCompleted = false;

            try
            {
                IsCompletingSetup = true;
                SetCompletionStatus(nameof(Resources.Setup_CompletionRunning));

                var request = new SetupCompletionRequest(CreateCompletionConfiguration(), RepositoryLocationPath);
                var result = await _setupCompletionService.CompleteAsync(request, operationCancellation.Token).ConfigureAwait(true);

                ApplySetupCompletionResult(result);
                setupCompleted = result.IsSuccessful;
            }
            catch (OperationCanceledException)
            {
                SetCompletionStatus(nameof(Resources.Setup_CompletionCanceled));
            }
            catch
            {
                // The service normally converts technical failures into structured
                // results. This boundary protects the UI from unexpected failures.
                SetCompletionStatus(nameof(Resources.Setup_CompletionFailed));
            }
            finally
            {
                CompleteOperation(ref _setupCompletionCancellation, operationCancellation);
                IsCompletingSetup = false;
            }

            if (setupCompleted)
            {
                // The composition root owns configuration publication, Persistence
                // initialization, first-user detection, MIRAS and final navigation.
                _eventAggregator.GetEvent<MachineSetupCompletedEvent>().Publish();
            }
        }

        private void ExecuteContinue()
        {
            CompletionStatusText = string.Empty;

            if (IsDatabaseStep && CanContinueFromDatabase)
            {
                CurrentStep = RepositoryStep;
            }
            else if (IsRepositoryStep && CanContinueFromRepository)
            {
                CurrentStep = VerificationStep;
            }
            else if (IsVerificationStep)
            {
                CurrentStep = CompletionStep;
            }
        }

        private void ExecuteReturnToImaging() =>
            // Region navigation belongs to the Setup coordinator. The embedded view
            // does not own an attached RegionManager and must not resolve one itself.
            _regionManager.RequestNavigate(RegionNames.ContentRegion, NavigationNames.Imaging);

        private void ExecuteSelectRepositoryLocation()
        {
            var fileDialogService = _application.DialogService?.FileDialogService ?? throw new InvalidOperationException("The WPF file dialog service has not been initialized.");
            var selectedPath = fileDialogService.SelectFolder(Resources.Setup_RepositoryFolderDialogTitle, string.IsNullOrWhiteSpace(RepositoryLocationPath) ? null : RepositoryLocationPath);

            if (!string.IsNullOrWhiteSpace(selectedPath))
            {
                RepositoryLocationPath = selectedPath;
            }
        }

        private async void ExecuteTestDatabaseConnection()
        {
            CancelAndDispose(ref _databaseTestCancellation);

            var operationCancellation = new CancellationTokenSource();
            _databaseTestCancellation = operationCancellation;

            try
            {
                IsTestingDatabase = true;
                IsDatabaseConnectionSuccessful = null;
                SetDatabaseStatus(nameof(Resources.Setup_DatabaseConnectionTesting));

                var isSuccessful = await _configurationService.TestDatabaseConnectionAsync(new SetupDatabaseConfiguration(ConnectionString), operationCancellation.Token).ConfigureAwait(true);

                IsDatabaseConnectionSuccessful = isSuccessful;
                SetDatabaseStatus(isSuccessful ? nameof(Resources.Setup_DatabaseConnectionSuccessful) : nameof(Resources.Setup_DatabaseConnectionFailed));
            }
            catch (OperationCanceledException)
            {
                IsDatabaseConnectionSuccessful = null;
                SetDatabaseStatus(nameof(Resources.Setup_DatabaseConnectionCanceled));
            }
            catch
            {
                IsDatabaseConnectionSuccessful = false;
                SetDatabaseStatus(nameof(Resources.Setup_DatabaseConnectionFailed));
            }
            finally
            {
                CompleteOperation(ref _databaseTestCancellation, operationCancellation);
                IsTestingDatabase = false;
            }
        }

        private void ExecuteUseLocalDatabase() => ConnectionString = DefaultLocalDbConnectionString;

        private async void ExecuteValidateRepositoryLocation()
        {
            CancelAndDispose(ref _repositoryValidationCancellation);

            var operationCancellation = new CancellationTokenSource();
            _repositoryValidationCancellation = operationCancellation;

            try
            {
                IsValidatingRepositoryLocation = true;
                IsRepositoryLocationValid = null;
                SetRepositoryStatus(nameof(Resources.Setup_RepositoryValidationRunning));

                var result = await _repositoryLocationValidationService.ValidateAsync(RepositoryLocationPath, operationCancellation.Token).ConfigureAwait(true);
                ApplyRepositoryValidationResult(result);
            }
            catch (OperationCanceledException)
            {
                IsRepositoryLocationValid = null;
                SetRepositoryStatus(nameof(Resources.Setup_RepositoryValidationCanceled));
            }
            catch
            {
                IsRepositoryLocationValid = false;
                SetRepositoryStatus(nameof(Resources.Setup_RepositoryValidationFailed));
            }
            finally
            {
                CompleteOperation(ref _repositoryValidationCancellation, operationCancellation);
                IsValidatingRepositoryLocation = false;
            }
        }

        private void RaiseCommandStates()
        {
            RaisePropertyChanged(nameof(CanContinueFromDatabase));
            RaisePropertyChanged(nameof(CanContinueFromRepository));
            RaisePropertyChanged(nameof(IsSetupInteractionEnabled));
            _backCommand?.RaiseCanExecuteChanged();
            _cancelSetupCompletionCommand?.RaiseCanExecuteChanged();
            _completeSetupCommand?.RaiseCanExecuteChanged();
            _returnToImagingCommand?.RaiseCanExecuteChanged();
            _continueCommand?.RaiseCanExecuteChanged();
            _selectRepositoryLocationCommand?.RaiseCanExecuteChanged();
            _testDatabaseConnectionCommand?.RaiseCanExecuteChanged();
            _useLocalDatabaseCommand?.RaiseCanExecuteChanged();
            _validateRepositoryLocationCommand?.RaiseCanExecuteChanged();
        }

        private sealed class SetupApplicationConfiguration(IDatabaseConfiguration database, IRepositoryConfiguration repository, ISecurityConfiguration security, int setupVersion) : IApplicationConfiguration
        {
            public IDatabaseConfiguration Database { get; } = database;

            public bool IsSetupComplete => false;

            public IRepositoryConfiguration Repository { get; } = repository;

            public ISecurityConfiguration Security { get; } = security;

            public int SetupVersion { get; } = setupVersion;
        }

        private sealed class SetupDatabaseConfiguration(string connectionString) : IDatabaseConfiguration
        {
            public string ConnectionString { get; } = connectionString;
        }
        private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
        {
            // Reproject only visible messages; never repeat setup, database or repository operations.
            ReprojectStatuses();
        }

        private void ReprojectStatuses()
        {
            DatabaseStatusText = ResolveStatus(_databaseStatusResourceKey);
            RepositoryStatusText = ResolveStatus(_repositoryStatusResourceKey);
            CompletionStatusText = ResolveStatus(_completionStatusResourceKey);
        }

        private string ResolveStatus(string? resourceKey) => resourceKey is null ? string.Empty : Resources.ResourceManager.GetString(resourceKey, _cultureService.CurrentCulture) ?? string.Empty;

        private void SetDatabaseStatus(string key) { _databaseStatusResourceKey = key; DatabaseStatusText = ResolveStatus(key); }
        private void SetRepositoryStatus(string key) { _repositoryStatusResourceKey = key; RepositoryStatusText = ResolveStatus(key); }
        private void SetCompletionStatus(string key) { _completionStatusResourceKey = key; CompletionStatusText = ResolveStatus(key); }

    }
}