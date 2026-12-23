using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using System.Windows;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Core.Events;
using MarcusRunge.Mopr.Workbench.Core.Mvvm;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Events;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Models;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Studies;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.Studies;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts.Imaging;
using PrismDialogService = Prism.Dialogs.IDialogService;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed class ImagingCommandBarViewModel : ViewModelBase
    {
        private const string ImportDialogName = "ImportView";
        private const string SelectedSeriesRequestsParameterName = "SelectedSeriesRequests";
        private const string StudySelectionDialogName = "StudySelectionView";
        private const string UnsavedChangesDialogName = "UnsavedChangesDialogView";
        private readonly ICore _core;
        private readonly IApplicationCultureService _cultureService;
        private readonly PrismDialogService _dialogService;
        private readonly IEventAggregator _eventAggregator;
        private readonly IImagingSessionApplicationService _imagingSessionApplicationService;
        private readonly IImagingSessionService _imagingSessionService;
        private readonly IImportedSeriesLoadService _importedSeriesLoader;
        private readonly IImagingMeasurementTypeSelectionService _measurementTypeSelectionService;
        private readonly IPersistenceOperationState? _persistenceState;
        private readonly IApplication _wpf;
        private MeasurementType _activeMeasurementType;
        private ImagingTool _activeTool;
        private DelegateCommand? _applyCtBoneWindowCommand, _applyCtBrainWindowCommand, _applyCtLungWindowCommand, _applyCtMediastinumWindowCommand, _cancelOpenCommand, _closeStudyCommand, _crosshairCommand, _flipHorizontalCommand, _flipVerticalCommand, _importCommand, _layoutCommand, _measureCommand, _openCommand, _openImportedSeriesCommand, _panCommand, _resetFlipCommand, _resetRotationCommand, _resetViewCommand, _resetWindowLevelToDefaultCommand, _rotateLeftCommand, _rotateRightCommand, _saveCommand, _windowLevelCommand, _zoomCommand;
        private ImagingLayout _currentLayout;

        private bool _isBusy;

        private bool _isImportedSeriesLoading;
        private CancellationTokenSource? _openCancellationTokenSource, _saveCancellationTokenSource;

        private string _statusText = Resources.CommandBar_Status;

        public ImagingCommandBarViewModel(ICore core, IApplication wpf, PrismDialogService dialogService, IEventAggregator eventAggregator, ViewportSynchronizationSettingsViewModel viewportSynchronization, IImagingMeasurementTypeSelectionService measurementTypeSelectionService, IApplicationCultureService cultureService)
        {
            _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
            _cultureService.CultureChanged += OnCultureChanged;
            _core = core ?? throw new ArgumentNullException(nameof(core));
            _wpf = wpf ?? throw new ArgumentNullException(nameof(wpf));
            _persistenceState = _wpf.PersistenceOperationState;
            if (_persistenceState is not null) WeakEventManager<IPersistenceOperationState, PersistenceOperationStateChangedEventArgs>.AddHandler(_persistenceState, nameof(IPersistenceOperationState.StateChanged), OnPersistenceStateChanged);
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
            _eventAggregator = eventAggregator ?? throw new ArgumentNullException(nameof(eventAggregator));
            ViewportSynchronization = viewportSynchronization ?? throw new ArgumentNullException(nameof(viewportSynchronization));
            _measurementTypeSelectionService = measurementTypeSelectionService ?? throw new ArgumentNullException(nameof(measurementTypeSelectionService));
            _activeMeasurementType = _measurementTypeSelectionService.ActiveMeasurementType;
            _measurementTypeSelectionService.ActiveMeasurementTypeChanged += OnActiveMeasurementTypeChanged;
            _importedSeriesLoader = _wpf.StudiesService?.ImportedSeriesLoader ?? throw new InvalidOperationException("The imported-series loader has not been initialized.");
            _imagingSessionApplicationService = _wpf.ImagingSession ?? throw new InvalidOperationException("The imaging session application service has not been initialized.");
            _imagingSessionService = _core.ImagingService?.ImagingSessionService ?? throw new InvalidOperationException("The imaging session service has not been initialized.");

            _core.ImagingService!.ImagingToolService!.ActiveToolChanged += OnActiveToolChanged;
            _imagingSessionService.StateChanged += OnImagingSessionStateChanged;
            _core.ImagingService.ImagingLayoutService!.CurrentLayoutChanged += OnCurrentLayoutChanged;

            _activeTool = _core.ImagingService.ImagingToolService.ActiveTool;
            _currentLayout = _core.ImagingService.ImagingLayoutService.CurrentLayout;
            _eventAggregator.GetEvent<GlobalStatusChangedEvent>().Publish(StatusText);
        }

        public MeasurementType ActiveMeasurementType
        {
            get => _activeMeasurementType;
            set => _measurementTypeSelectionService.SetActiveMeasurementType(value);
        }

        public ImagingTool ActiveTool
        {
            get => _activeTool;
            private set
            {
                if (!SetProperty(ref _activeTool, value))
                {
                    return;
                }

                RaisePropertyChanged(nameof(IsZoomActive));
                RaisePropertyChanged(nameof(IsPanActive));
                RaisePropertyChanged(nameof(IsWindowLevelActive));
                RaisePropertyChanged(nameof(IsCrosshairActive));
                RaisePropertyChanged(nameof(IsMeasureActive));
            }
        }

        public DelegateCommand ApplyCtBoneWindowCommand => _applyCtBoneWindowCommand ??= new DelegateCommand(ApplyBoneWindow);

        public DelegateCommand ApplyCtBrainWindowCommand => _applyCtBrainWindowCommand ??= new DelegateCommand(ApplyBrainWindow);

        public DelegateCommand ApplyCtLungWindowCommand => _applyCtLungWindowCommand ??= new DelegateCommand(ApplyLungWindow);

        public DelegateCommand ApplyCtMediastinumWindowCommand => _applyCtMediastinumWindowCommand ??= new DelegateCommand(ApplyMediastinumWindow);

        public DelegateCommand CancelOpenCommand => _cancelOpenCommand ??= new DelegateCommand(CancelOpen, CanCancelOpen);

        public DelegateCommand CloseStudyCommand => _closeStudyCommand ??= new DelegateCommand(CloseStudy, CanCloseStudy);

        public DelegateCommand CrosshairCommand => _crosshairCommand ??= new DelegateCommand(ActivateCrosshair);

        public ImagingLayout CurrentLayout
        {
            get => _currentLayout;
            private set
            {
                if (SetProperty(ref _currentLayout, value)) RaisePropertyChanged(nameof(CurrentLayoutDisplayText));
            }
        }

        public string CurrentLayoutDisplayText => CurrentLayout switch
        {
            ImagingLayout.Single => GetCommandBarResource(nameof(Resources.CommandBar_Layout_Single)),
            ImagingLayout.TwoByTwo => GetCommandBarResource(nameof(Resources.CommandBar_Layout_TwoByTwo)),
            ImagingLayout.Mpr => GetCommandBarResource(nameof(Resources.CommandBar_Layout_Mpr)),
            ImagingLayout.AxialSagittalCoronal => GetCommandBarResource(nameof(Resources.CommandBar_Layout_AxialSagittalCoronal)),
            _ => GetCommandBarResource(nameof(Resources.CommandBar_Layout))
        };

        public DelegateCommand FlipHorizontalCommand => _flipHorizontalCommand ??= new DelegateCommand(() => PublishViewportTransformCommand(ViewportTransformCommand.FlipHorizontal));
        public DelegateCommand FlipVerticalCommand => _flipVerticalCommand ??= new DelegateCommand(() => PublishViewportTransformCommand(ViewportTransformCommand.FlipVertical));

        public DelegateCommand ImportCommand => _importCommand ??= new DelegateCommand(OpenImport, CanOpenImport);

        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (!SetProperty(ref _isBusy, value))
                {
                    return;
                }

                _openCommand?.RaiseCanExecuteChanged();
                _openImportedSeriesCommand?.RaiseCanExecuteChanged();
                _importCommand?.RaiseCanExecuteChanged();
                _cancelOpenCommand?.RaiseCanExecuteChanged();
                _closeStudyCommand?.RaiseCanExecuteChanged();
                _saveCommand?.RaiseCanExecuteChanged();
                RaisePropertyChanged(nameof(OpenButtonText));
                RaisePropertyChanged(nameof(IsCancelVisible));
            }
        }

        public bool IsCancelVisible => IsBusy;

        public bool IsCrosshairActive => ActiveTool == ImagingTool.Crosshair;

        public bool IsImportedSeriesLoading
        {
            get => _isImportedSeriesLoading;
            private set => SetProperty(ref _isImportedSeriesLoading, value);
        }

        public bool IsMeasureActive => ActiveTool == ImagingTool.Measure;
        public bool IsPanActive => ActiveTool == ImagingTool.Pan;
        public bool IsWindowLevelActive => ActiveTool == ImagingTool.WindowLevel;
        public bool IsZoomActive => ActiveTool == ImagingTool.Zoom;
        public DelegateCommand LayoutCommand => _layoutCommand ??= new DelegateCommand(ChangeLayout);
        public DelegateCommand MeasureCommand => _measureCommand ??= new DelegateCommand(ActivateMeasure);
        public IReadOnlyList<MeasurementType> MeasurementTypes { get; } = [MeasurementType.Length, MeasurementType.Angle, MeasurementType.Ellipse, MeasurementType.Rectangle, MeasurementType.Polygon, MeasurementType.Freehand, MeasurementType.Annotation];
        public string OpenButtonText => IsBusy ? Resources.CommandBar_Load : Resources.CommandBar_Open;
        public DelegateCommand OpenCommand => _openCommand ??= new DelegateCommand(async () => await OpenAsync(), CanOpen);
        public DelegateCommand OpenImportedSeriesCommand => _openImportedSeriesCommand ??= new DelegateCommand(OpenImportedSeries, CanOpenImportedSeries);
        public DelegateCommand PanCommand => _panCommand ??= new DelegateCommand(ActivatePan);
        public DelegateCommand ResetFlipCommand => _resetFlipCommand ??= new DelegateCommand(() => PublishViewportTransformCommand(ViewportTransformCommand.ResetFlip));

        public DelegateCommand ResetRotationCommand => _resetRotationCommand ??= new DelegateCommand(() => PublishViewportTransformCommand(ViewportTransformCommand.ResetRotation));

        public DelegateCommand ResetViewCommand => _resetViewCommand ??= new DelegateCommand(ResetView);

        public DelegateCommand ResetWindowLevelToDefaultCommand => _resetWindowLevelToDefaultCommand ??= new DelegateCommand(ResetWindowLevelToDefault);
        public DelegateCommand RotateLeftCommand => _rotateLeftCommand ??= new DelegateCommand(() => PublishViewportTransformCommand(ViewportTransformCommand.RotateLeft));

        public DelegateCommand RotateRightCommand => _rotateRightCommand ??= new DelegateCommand(() => PublishViewportTransformCommand(ViewportTransformCommand.RotateRight));
        public DelegateCommand SaveCommand => _saveCommand ??= new DelegateCommand(Save, CanSave);

        public string StatusText
        {
            get => _statusText;
            private set
            {
                if (SetProperty(ref _statusText, value))
                {
                    _eventAggregator.GetEvent<GlobalStatusChangedEvent>().Publish(value);
                }
            }
        }

        public ViewportSynchronizationSettingsViewModel ViewportSynchronization { get; }

        public DelegateCommand WindowLevelCommand => _windowLevelCommand ??= new DelegateCommand(ActivateWindowLevel);

        public DelegateCommand ZoomCommand => _zoomCommand ??= new DelegateCommand(ActivateZoom);

        public override void Destroy()
        {
            _cultureService.CultureChanged -= OnCultureChanged;
            _core.ImagingService!.ImagingToolService!.ActiveToolChanged -= OnActiveToolChanged;
            _measurementTypeSelectionService.ActiveMeasurementTypeChanged -= OnActiveMeasurementTypeChanged;
            _core.ImagingService.ImagingLayoutService!.CurrentLayoutChanged -= OnCurrentLayoutChanged;
            _imagingSessionService.StateChanged -= OnImagingSessionStateChanged;

            _openCancellationTokenSource?.Cancel();
            _openCancellationTokenSource?.Dispose();
            _openCancellationTokenSource = null;

            base.Destroy();
        }

        private void ActivateCrosshair() => _core.ImagingService!.ImagingToolService!.SetActiveTool(ImagingTool.Crosshair);

        private void ActivateMeasure()
        {
            if (ActiveTool == ImagingTool.Measure)
            {
                _core.ImagingService!.ImagingToolService!.ClearActiveTool();
                return;
            }

            _core.ImagingService!.ImagingToolService!.SetActiveTool(ImagingTool.Measure);
        }

        private void ActivatePan()
        {
            if (ActiveTool == ImagingTool.Pan)
            {
                _core.ImagingService!.ImagingToolService!.ClearActiveTool();
                return;
            }

            _core.ImagingService!.ImagingToolService!.SetActiveTool(ImagingTool.Pan);
        }

        private void ActivateWindowLevel() => _core.ImagingService!.ImagingToolService!.SetActiveTool(ImagingTool.WindowLevel);

        private void ActivateZoom()
        {
            if (ActiveTool == ImagingTool.Zoom)
            {
                _core.ImagingService!.ImagingToolService!.ClearActiveTool();
                return;
            }

            _core.ImagingService!.ImagingToolService!.SetActiveTool(ImagingTool.Zoom);
        }

        private void ApplyBoneWindow() => _core.ImagingService!.ImagingWindowLevelService!.SetWindowLevel(windowCenter: 300, windowWidth: 1500);

        private void ApplyBrainWindow() => _core.ImagingService!.ImagingWindowLevelService!.SetWindowLevel(windowCenter: 40, windowWidth: 80);

        private void ApplyLungWindow() => _core.ImagingService!.ImagingWindowLevelService!.SetWindowLevel(windowCenter: -600, windowWidth: 1500);

        private void ApplyMediastinumWindow() => _core.ImagingService!.ImagingWindowLevelService!.SetWindowLevel(windowCenter: 40, windowWidth: 400);

        private bool CanCancelOpen() => IsBusy;

        private void CancelOpen()
        {
            if (_openCancellationTokenSource is null)
            {
                return;
            }

            StatusText = Resources.CommandBar_Canceling;
            _openCancellationTokenSource.Cancel();
        }

        private bool CanCloseStudy() => !IsBusy && _persistenceState?.IsBusy != true && _imagingSessionService.HasOpenStudy;

        private bool CanOpen() => !IsBusy && _persistenceState?.IsBusy != true;

        private bool CanOpenImport() => !IsBusy && _persistenceState?.IsBusy != true;

        private bool CanOpenImportedSeries() => !IsBusy && _persistenceState?.IsBusy != true;

        private bool CanSave() => !IsBusy && _persistenceState?.IsBusy != true && _imagingSessionService.HasOpenStudy && _imagingSessionService.HasUnsavedChanges;

        private void ChangeLayout() => _core.ImagingService!.ImagingLayoutService!.CycleNextLayout();

        private async void CloseStudy()
        {
            if (!CanCloseStudy()) return;

            if (!await ResolveUnsavedChangesAsync()) return;
            if (_imagingSessionService.HasUnsavedChanges) return;

            _imagingSessionService.Clear();
            StatusText = Resources.CommandBar_StudyClosed;
        }

        private async void ExecuteOpenImportedSeries(IDialogResult dialogResult)
        {
            try
            {
                await OpenImportedSeriesAsync(dialogResult);
            }
            catch (Exception exception)
            {
                StatusText = Resources.CommandBar_LoadError;
                System.Diagnostics.Debug.WriteLine(exception);
            }
        }

        private string GetCommandBarResource(string key) => Resources.ResourceManager.GetString(key, _cultureService.CurrentCulture) ?? throw new InvalidOperationException($"Missing command bar resource: {key}.");

        private void OnActiveMeasurementTypeChanged(object? sender, EventArgs e) => SetProperty(ref _activeMeasurementType, _measurementTypeSelectionService.ActiveMeasurementType, nameof(ActiveMeasurementType));

        private void OnActiveToolChanged(object? sender, ImagingToolChangedEventArgs e) => ActiveTool = e.NewTool;

        private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
        {
            // Only display projections change; tool selection, layout and session state remain untouched.
            RaisePropertyChanged(nameof(CurrentLayoutDisplayText));
            RaisePropertyChanged(nameof(OpenButtonText));
        }

        private void OnCurrentLayoutChanged(object? sender, ImagingLayoutChangedEventArgs e) => CurrentLayout = e.NewLayout;

        private void OnImagingSessionStateChanged(object? sender, EventArgs e)
        {
            _closeStudyCommand?.RaiseCanExecuteChanged();
            _saveCommand?.RaiseCanExecuteChanged();
        }

        private void OnPersistenceStateChanged(object? sender, PersistenceOperationStateChangedEventArgs args)
        {
            // Only commands that initiate database-dependent actions are refreshed.
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
            {
                _ = dispatcher.BeginInvoke(new Action(RaisePersistenceCommandStates));
                return;
            }

            RaisePersistenceCommandStates();
        }

        private async Task OpenAsync()
        {
            if (!CanOpen()) return;

            string previousStatusText = StatusText;
            Guid operationId = Guid.NewGuid();
            bool progressStarted = false;

            try
            {
                IsBusy = true;
                StatusText = Resources.CommandBar_SelectFolder;

                var folderPath = _wpf.DialogService!.FileDialogService!.SelectFolder(title: Resources.CommandBar_Open_DicomFolder);

                if (string.IsNullOrWhiteSpace(folderPath))
                {
                    StatusText = string.Empty;
                    return;
                }

                if (!await ResolveUnsavedChangesAsync())
                {
                    StatusText = previousStatusText;
                    return;
                }

                _openCancellationTokenSource = new CancellationTokenSource();
                _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(operationId, true, 0, 0));
                progressStarted = true;

                var progress = new Progress<ImagingStudyLoadProgress>(value =>
                {
                    // Ignore delayed progress notifications after the load has finished.
                    if (!progressStarted || _openCancellationTokenSource?.IsCancellationRequested != false) return;
                    _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(operationId, true, value.ProcessedFiles, value.TotalFiles));
                    StatusText = value.DisplayText;
                    if (value.ResourceKey is not null) _eventAggregator.GetEvent<GlobalLocalizedStatusChangedEvent>().Publish(value.ResourceKey);
                });

                await _core.ImagingService!.ImagingStudyService!.LoadStudyFromFolderAsync(
                    folderPath,
                    progress,
                    _openCancellationTokenSource.Token);

                if (_openCancellationTokenSource.IsCancellationRequested)
                {
                    StatusText = Resources.CommandBar_LoadCanceled;
                    return;
                }

                var summary = _core.ImagingService.ImagingStudyService.LastScanSummary;

                StatusText = summary?.DisplayText ?? string.Empty;
            }
            catch (OperationCanceledException) when (_openCancellationTokenSource?.IsCancellationRequested == true)
            {
                StatusText = Resources.CommandBar_LoadCanceled;
            }
            catch (Exception exception)
            {
                StatusText = Resources.CommandBar_LoadError;
                System.Diagnostics.Debug.WriteLine(exception);
            }
            finally
            {
                progressStarted = false;
                if (_openCancellationTokenSource is not null) _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(operationId, false, 0, 0));
                _openCancellationTokenSource?.Dispose();
                _openCancellationTokenSource = null;
                IsBusy = false;
            }
        }

        private void OpenImport()
        {
            if (!CanOpenImport())
            {
                return;
            }

            _dialogService.ShowDialog(ImportDialogName);
        }

        private void OpenImportedSeries()
        {
            if (!CanOpenImportedSeries()) return;

            _dialogService.ShowDialog(StudySelectionDialogName, result =>
            {
                if (result.Result != ButtonResult.OK) return;
                ExecuteOpenImportedSeries(result);
            });
        }

        private async Task OpenImportedSeriesAsync(IDialogResult dialogResult)
        {
            if (IsBusy)
            {
                return;
            }

            ImportedSeriesLoadRequest[] requests =
                dialogResult.Parameters.GetValue<ImportedSeriesLoadRequest[]>(SelectedSeriesRequestsParameterName) ?? [];

            if (requests.Length == 0)
            {
                PublishImportedSeriesStatus(nameof(Resources.CommandBar_ImportedSeriesSelectionInvalid));
                return;
            }

            string previousStatusText = StatusText;
            Guid operationId = Guid.NewGuid();

            try
            {
                IsBusy = true;
                IsImportedSeriesLoading = true;
                _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(operationId, true, 0, 0));
                PublishImportedSeriesStatus(nameof(Resources.CommandBar_ImportedSeriesResolving));
                _openCancellationTokenSource = new CancellationTokenSource();

                var progress = new Progress<ImagingStudyLoadProgress>(value =>
                {
                    // Progress<T> can deliver queued callbacks after the operation has ended.
                    if (!IsImportedSeriesLoading || _openCancellationTokenSource?.IsCancellationRequested != false) return;
                    _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(operationId, true, value.ProcessedFiles, value.TotalFiles));
                    StatusText = value.DisplayText;
                    if (value.ResourceKey is not null) _eventAggregator.GetEvent<GlobalLocalizedStatusChangedEvent>().Publish(value.ResourceKey);
                });

                ImportedStudyLoadResult loadResult = await _importedSeriesLoader.ResolveAsync(
                    requests,
                    _openCancellationTokenSource.Token);

                if (_openCancellationTokenSource.IsCancellationRequested)
                {
                    PublishImportedSeriesStatus(nameof(Resources.CommandBar_LoadCanceled));
                    return;
                }

                if (!loadResult.IsSuccessful ||
                    string.IsNullOrWhiteSpace(loadResult.StudyInstanceUid) ||
                    loadResult.Series.Count == 0)
                {
                    foreach (var technicalError in loadResult.TechnicalErrors)
                    {
                        System.Diagnostics.Debug.WriteLine(technicalError);
                    }

                    PublishImportedSeriesStatus(nameof(Resources.CommandBar_ImportedSeriesUnavailable));
                    return;
                }

                ImagingSeriesLoadRequest[] imagingRequests =
                [
                    .. loadResult.Series.Select(series =>
                new ImagingSeriesLoadRequest(series.SeriesInstanceUid!, series.Files))
                ];

                // Resolve and validate the complete target study before asking the user
                // to discard the current session. Invalid repository data must never
                // cause existing unsaved changes to be lost.
                if (!await ResolveUnsavedChangesAsync())
                {
                    StatusText = previousStatusText;
                    return;
                }

                await _core.ImagingService!.ImagingStudyService!.LoadStudyFromSeriesAsync(
                    loadResult.StudyInstanceUid,
                    imagingRequests,
                    progress,
                    _openCancellationTokenSource.Token);

                PublishImportedSeriesStatus(nameof(Resources.CommandBar_ImportedSeriesLoaded));
            }
            catch (OperationCanceledException) when (_openCancellationTokenSource?.IsCancellationRequested == true)
            {
                PublishImportedSeriesStatus(nameof(Resources.CommandBar_LoadCanceled));
            }
            catch (Exception exception)
            {
                PublishImportedSeriesStatus(nameof(Resources.CommandBar_LoadError));
                System.Diagnostics.Debug.WriteLine(exception);
            }
            finally
            {
                _openCancellationTokenSource?.Dispose();
                _openCancellationTokenSource = null;
                IsImportedSeriesLoading = false;
                _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(operationId, false, 0, 0));
                IsBusy = false;
            }
        }

        private void PublishImportedSeriesStatus(string resourceKey)
        {
            // Publish the translated text first, then its language-neutral resource identity.
            // This keeps the shell status reprojectable when the application culture changes.
            StatusText = GetCommandBarResource(resourceKey);
            _eventAggregator.GetEvent<GlobalModuleLocalizedStatusChangedEvent>().Publish(new GlobalModuleLocalizedStatus(Resources.ResourceManager, resourceKey));
        }

        private void PublishViewportTransformCommand(ViewportTransformCommand command) => _eventAggregator.GetEvent<ViewportTransformCommandRequestedEvent>().Publish(command);

        private void RaisePersistenceCommandStates()
        {
            _openCommand?.RaiseCanExecuteChanged();
            _openImportedSeriesCommand?.RaiseCanExecuteChanged();
            _importCommand?.RaiseCanExecuteChanged();
            _closeStudyCommand?.RaiseCanExecuteChanged();
            _saveCommand?.RaiseCanExecuteChanged();
        }

        private void ResetView()
        {
            PublishViewportTransformCommand(ViewportTransformCommand.ResetViewTransform);
            _core.ImagingService!.ImagingViewportService!.Reset();
            _core.ImagingService.ImagingWindowLevelService!.ResetWindowLevelToDefault();
            _core.ImagingService.ImagingToolService!.ClearActiveTool();
        }

        private void ResetWindowLevelToDefault() => _core.ImagingService!.ImagingWindowLevelService!.ResetWindowLevelToDefault();

        private async Task<bool> ResolveUnsavedChangesAsync()
        {
            if (!_imagingSessionService.HasUnsavedChanges) return true;

            var completionSource = new TaskCompletionSource<UnsavedChangesDecision>(TaskCreationOptions.RunContinuationsAsynchronously);
            _dialogService.ShowDialog(UnsavedChangesDialogName, result =>
            {
                UnsavedChangesDecision decision = result.Parameters.TryGetValue(UnsavedChangesDialogViewModel.DecisionParameterName, out UnsavedChangesDecision selectedDecision) ? selectedDecision : UnsavedChangesDecision.Cancel;
                completionSource.TrySetResult(decision);
            });
            UnsavedChangesDecision decision = await completionSource.Task;

            if (decision == UnsavedChangesDecision.Cancel) return false;
            if (decision == UnsavedChangesDecision.Discard)
            {
                _imagingSessionService.DiscardChangesAndClear();
                return true;
            }

            _saveCancellationTokenSource?.Cancel();
            _saveCancellationTokenSource?.Dispose();
            _saveCancellationTokenSource = new CancellationTokenSource();
            CancellationToken cancellationToken = _saveCancellationTokenSource.Token;
            Guid saveOperationId = Guid.NewGuid();
            IsBusy = true;
            _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(saveOperationId, true, 0, 0));
            PublishImportedSeriesStatus(nameof(Resources.CommandBar_Saving));

            try
            {
                await _imagingSessionApplicationService.SaveAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (_imagingSessionService.HasUnsavedChanges)
                {
                    PublishImportedSeriesStatus(nameof(Resources.CommandBar_SaveCompletedWithRemainingChanges));
                    return false;
                }

                PublishImportedSeriesStatus(nameof(Resources.CommandBar_SaveCompleted));
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                PublishImportedSeriesStatus(nameof(Resources.CommandBar_SaveCanceled));
                return false;
            }
            catch (Exception exception)
            {
                PublishImportedSeriesStatus(nameof(Resources.CommandBar_SaveFailed));
                _wpf.ReportException(exception);
                return false;
            }
            finally
            {
                _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(saveOperationId, false, 0, 0));
                IsBusy = false;
                _saveCommand?.RaiseCanExecuteChanged();
            }
        }

        private async void Save()
        {
            if (!CanSave()) return;

            _saveCancellationTokenSource?.Cancel();
            _saveCancellationTokenSource?.Dispose();
            _saveCancellationTokenSource = new CancellationTokenSource();
            CancellationToken cancellationToken = _saveCancellationTokenSource.Token;
            Guid saveOperationId = Guid.NewGuid();
            IsBusy = true;
            _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(saveOperationId, true, 0, 0));
            PublishImportedSeriesStatus(nameof(Resources.CommandBar_Saving));

            try
            {
                await _imagingSessionApplicationService.SaveAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                PublishImportedSeriesStatus(_imagingSessionService.HasUnsavedChanges ? nameof(Resources.CommandBar_SaveCompletedWithRemainingChanges) : nameof(Resources.CommandBar_SaveCompleted));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                PublishImportedSeriesStatus(nameof(Resources.CommandBar_SaveCanceled));
            }
            catch (Exception exception)
            {
                PublishImportedSeriesStatus(nameof(Resources.CommandBar_SaveFailed));
                _wpf.ReportException(exception);
            }
            finally
            {
                _eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>().Publish(new GlobalOperationProgress(saveOperationId, false, 0, 0));
                IsBusy = false;
                _saveCommand?.RaiseCanExecuteChanged();
            }
        }
    }
}