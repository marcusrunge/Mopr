using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using System.Windows;
using MarcusRunge.Mopr.Workbench.Modules.Setup.Properties;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.RepositoryAdministration;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.RepositoryAdministration;
using Prism.Commands;
using Prism.Mvvm;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MarcusRunge.Mopr.Workbench.Modules.Setup.ViewModels;

/// <summary>
/// Provides repository-location discovery, validation, creation, editing, and persistence.
/// </summary>
public sealed class RepositoryAdministrationViewModel : BindableBase
{
    private readonly IRepositoryLocationAdministrationService _administrationService;
    private readonly IApplication _application;
    private readonly IApplicationCultureService _cultureService;
    private readonly IPersistenceOperationState? _persistenceState;
    private string? _statusResourceKey;
    private readonly CancellationToken _applicationStopping;
    private DelegateCommand? _cancelCommand, _cancelCreateCommand, _discardCommand, _newCommand, _saveCommand, _selectFolderCommand, _validateCommand;
    private DelegateCommand? _cancelDeleteCommand;
    private DelegateCommand? _confirmDeleteCommand;
    private bool _isBusy, _isCreating, _isDefaultRepository, _isPathValidated, _isRepositoryEnabled;
    private bool _isDeleteConfirmationVisible;
    private CancellationTokenSource? _operationCancellationSource;
    private string _repositoryName = string.Empty, _repositoryPath = string.Empty, _statusText = string.Empty;
    private DelegateCommand? _requestDeleteCommand;
    private RepositoryLocationItemViewModel? _selectedLocation;

    /// <summary>Initializes a new instance of the <see cref="RepositoryAdministrationViewModel"/> class.</summary>
    public RepositoryAdministrationViewModel(IApplication application, ILifetimeService lifetimeService, IApplicationCultureService cultureService)
    {
        _administrationService = (application ?? throw new ArgumentNullException(nameof(application))).RepositoryAdministration ?? throw new InvalidOperationException("The repository-location administration service has not been initialized.");
        _application = application;
        ArgumentNullException.ThrowIfNull(lifetimeService);
        _applicationStopping = lifetimeService.ApplicationStopping;
        _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
        _persistenceState = application.PersistenceOperationState;
        if (_persistenceState is not null) WeakEventManager<IPersistenceOperationState, PersistenceOperationStateChangedEventArgs>.AddHandler(_persistenceState, nameof(IPersistenceOperationState.StateChanged), OnPersistenceStateChanged);
        WeakEventManager<IApplicationCultureService, ApplicationCultureChangedEventArgs>.AddHandler(_cultureService, nameof(IApplicationCultureService.CultureChanged), OnCultureChanged);
        _ = LoadLocationsAsync(_applicationStopping);
    }

    /// <summary>Gets the command that cancels the active repository operation.</summary>
    public DelegateCommand CancelCommand => _cancelCommand ??= new DelegateCommand(ExecuteCancel, () => IsBusy && _operationCancellationSource is not null);

    /// <summary>Gets the command that cancels creation.</summary>
    public DelegateCommand CancelCreateCommand => _cancelCreateCommand ??= new DelegateCommand(ExecuteCancelCreate, () => !IsBusy && IsCreating);

    /// <summary>
    /// Gets the command that cancels repository-location deletion.
    /// </summary>
    public DelegateCommand CancelDeleteCommand => _cancelDeleteCommand ??= new DelegateCommand(ExecuteCancelDelete, () => !IsBusy && IsDeleteConfirmationVisible);

    /// <summary>Gets a value indicating whether the enabled state may be changed.</summary>
    public bool CanChangeRepositoryEnabled => IsInteractionEnabled && !IsDefaultRepository;

    /// <summary>
    /// Gets a value indicating whether the selected repository location may be removed.
    /// </summary>
    public bool CanDeleteSelectedLocation => !IsBusy && _persistenceState?.IsBusy != true && !IsCreating && !IsDirty && SelectedLocation is { IsDefault: false };

    /// <summary>Gets a value indicating whether another location may be selected.</summary>
    public bool CanSelectLocation => IsInteractionEnabled && !IsCreating && !IsDirty;

    /// <summary>
    /// Gets the command that confirms repository-location deletion.
    /// </summary>
    public DelegateCommand ConfirmDeleteCommand => _confirmDeleteCommand ??= new DelegateCommand(ExecuteConfirmDelete, () => CanDeleteSelectedLocation && IsDeleteConfirmationVisible);

    /// <summary>
    /// Gets the name of the repository location awaiting deletion confirmation.
    /// </summary>
    public string DeleteConfirmationRepositoryName => SelectedLocation?.Name ?? string.Empty;

    /// <summary>Gets the command that discards update changes.</summary>
    public DelegateCommand DiscardCommand => _discardCommand ??= new DelegateCommand(ExecuteDiscard, () => !IsBusy && !IsCreating && IsDirty);

    /// <summary>Gets a value indicating whether an operation is running.</summary>
    public bool IsBusy
    { get => _isBusy; private set { if (!SetProperty(ref _isBusy, value)) return; RaisePropertyChanged(nameof(IsInteractionEnabled)); RaiseEditorState(); } }

    /// <summary>Gets a value indicating whether a new repository location is being created.</summary>
    public bool IsCreating
    { get => _isCreating; private set { if (!SetProperty(ref _isCreating, value)) return; RaiseEditorState(); } }

    /// <summary>Gets or sets whether the edited location is the default import target.</summary>
    public bool IsDefaultRepository
    { get => _isDefaultRepository; set { if (!IsCreating && SelectedLocation?.IsDefault == true && !value || !SetProperty(ref _isDefaultRepository, value)) return; if (value && !IsRepositoryEnabled) { _isRepositoryEnabled = true; RaisePropertyChanged(nameof(IsRepositoryEnabled)); } OnEditorChanged(false); } }

    /// <summary>
    /// Gets a value indicating whether the deletion confirmation is visible.
    /// </summary>
    public bool IsDeleteConfirmationVisible
    {
        get => _isDeleteConfirmationVisible;
        private set
        {
            if (!SetProperty(ref _isDeleteConfirmationVisible, value)) return;

            RaisePropertyChanged(nameof(CanDeleteSelectedLocation));
            RaiseDeleteCommandStates();
        }
    }

    /// <summary>Gets a value indicating whether the editor contains unsaved values.</summary>
    public bool IsDirty => IsCreating ? !string.IsNullOrWhiteSpace(RepositoryName) || !string.IsNullOrWhiteSpace(RepositoryPath) || !IsRepositoryEnabled || IsDefaultRepository : SelectedLocation is not null && (!string.Equals(RepositoryName.Trim(), SelectedLocation.Name, StringComparison.Ordinal) || !string.Equals(RepositoryPath.Trim(), SelectedLocation.RootPath, StringComparison.OrdinalIgnoreCase) || IsRepositoryEnabled != SelectedLocation.IsEnabled || IsDefaultRepository != SelectedLocation.IsDefault);

    /// <summary>Gets a value indicating whether the user can interact with the view.</summary>
    public bool IsInteractionEnabled => !IsBusy;

    /// <summary>Gets or sets whether the edited location accepts new imports.</summary>
    public bool IsRepositoryEnabled
    { get => _isRepositoryEnabled; set { if (IsDefaultRepository && !value || !SetProperty(ref _isRepositoryEnabled, value)) return; OnEditorChanged(false); } }

    /// <summary>Gets every configured repository location.</summary>
    public ObservableCollection<RepositoryLocationItemViewModel> Locations { get; } = [];

    /// <summary>Gets the command that starts repository creation.</summary>
    public DelegateCommand NewCommand => _newCommand ??= new DelegateCommand(ExecuteNew, () => !IsBusy && !IsCreating && !IsDirty);

    /// <summary>Gets or sets the user-facing repository name.</summary>
    public string RepositoryName
    { get => _repositoryName; set { if (!SetProperty(ref _repositoryName, value)) return; OnEditorChanged(false); } }

    /// <summary>Gets or sets the repository root path.</summary>
    public string RepositoryPath
    { get => _repositoryPath; set { if (!SetProperty(ref _repositoryPath, value)) return; OnEditorChanged(true); } }

    /// <summary>
    /// Gets the command that opens repository-location deletion confirmation.
    /// </summary>
    public DelegateCommand RequestDeleteCommand => _requestDeleteCommand ??= new DelegateCommand(ExecuteRequestDelete, () => CanDeleteSelectedLocation && !IsDeleteConfirmationVisible);

    /// <summary>Gets the command that creates or updates the edited location.</summary>
    public DelegateCommand SaveCommand => _saveCommand ??= new DelegateCommand(ExecuteSave, CanSave);

    /// <summary>Gets or sets the selected persisted repository location.</summary>
    public RepositoryLocationItemViewModel? SelectedLocation
    {
        get => _selectedLocation;
        set
        {
            if (IsCreating || IsDirty || !SetProperty(ref _selectedLocation, value))
            {
                return;
            }

            IsDeleteConfirmationVisible = false;
            ApplySelection(value);
        }
    }

    /// <summary>Gets the command that opens the folder-selection dialog.</summary>
    public DelegateCommand SelectFolderCommand => _selectFolderCommand ??= new DelegateCommand(ExecuteSelectFolder, () => !IsBusy && (IsCreating || SelectedLocation is not null));

    /// <summary>Gets the current localized operation status.</summary>
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }

    private void SetLocalizedStatus(string? resourceKey)
    {
        _statusResourceKey = resourceKey;
        ReprojectStatus();
    }

    private void ReprojectStatus() => StatusText = _statusResourceKey is null ? string.Empty : Resources.ResourceManager.GetString(_statusResourceKey, _cultureService.CurrentCulture) ?? string.Empty;

    private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e) => ReprojectStatus();

    /// <summary>Gets the command that validates the edited root path.</summary>
    public DelegateCommand ValidateCommand => _validateCommand ??= new DelegateCommand(ExecuteValidate, () => !IsBusy && (IsCreating || SelectedLocation is not null) && !string.IsNullOrWhiteSpace(RepositoryPath));

    private void ApplySelection(RepositoryLocationItemViewModel? location)
    {
        _repositoryName = location?.Name ?? string.Empty;
        _repositoryPath = location?.RootPath ?? string.Empty;
        _isRepositoryEnabled = location?.IsEnabled ?? false;
        _isDefaultRepository = location?.IsDefault ?? false;
        _isPathValidated = location is not null;
        RaiseEditorProperties();
        SetLocalizedStatus(null);
    }

    private bool CanSave() => !IsBusy && _persistenceState?.IsBusy != true && (IsCreating || SelectedLocation is not null) && (IsCreating || IsDirty) && _isPathValidated && !string.IsNullOrWhiteSpace(RepositoryName) && !string.IsNullOrWhiteSpace(RepositoryPath) && (!IsDefaultRepository || IsRepositoryEnabled);

    private async Task DeleteSelectedLocationAsync(CancellationToken cancellationToken)
    {
        var selectedLocation = SelectedLocation;
        if (selectedLocation is null || selectedLocation.IsDefault)
        {
            return;
        }

        try
        {
            SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Deleting));

            var request = new RepositoryLocationDeleteRequest(
                selectedLocation.Id,
                [.. selectedLocation.RowVersion]);

            var result = await _administrationService.DeleteAsync(request, cancellationToken).ConfigureAwait(true);

            if (result.IsSuccess)
            {
                IsDeleteConfirmationVisible = false;

                await LoadLocationsAsync(cancellationToken)
                    .ConfigureAwait(true);

                SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Deleted));
                return;
            }

            SetLocalizedStatus(result.IsConflict ? nameof(Resources.RepositoryAdministration_DeleteConflict) : result.IsDefaultRepository ? nameof(Resources.RepositoryAdministration_DeleteDefaultRepository) : result.IsInUse ? nameof(Resources.RepositoryAdministration_DeleteInUse) : result.IsNotFound ? nameof(Resources.RepositoryAdministration_NotFound) : result.IsUnauthorized ? nameof(Resources.RepositoryAdministration_Unauthorized) : nameof(Resources.RepositoryAdministration_DeleteFailed));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Canceled));
        }
        catch
        {
            SetLocalizedStatus(nameof(Resources.RepositoryAdministration_DeleteFailed));
        }
    }

    private void ExecuteCancel() => _operationCancellationSource?.Cancel();

    private void ExecuteCancelCreate()
    {
        var selectedLocation = Locations.FirstOrDefault(location => location.IsDefault) ?? Locations.FirstOrDefault();

        _selectedLocation = selectedLocation;
        RaisePropertyChanged(nameof(SelectedLocation));

        IsCreating = false;
        ApplySelection(selectedLocation);
        SetLocalizedStatus(nameof(Resources.RepositoryAdministration_CreationCanceled));
    }

    private void ExecuteCancelDelete()
    {
        IsDeleteConfirmationVisible = false;
        SetLocalizedStatus(null);
    }

    private void ExecuteConfirmDelete() => _ = RunOperationAsync(DeleteSelectedLocationAsync);

    private void ExecuteDiscard()
    {
        IsDeleteConfirmationVisible = false;
        ApplySelection(SelectedLocation);
        SetLocalizedStatus(nameof(Resources.RepositoryAdministration_ChangesDiscarded));
    }

    private void ExecuteNew()
    {
        IsDeleteConfirmationVisible = false;
        _selectedLocation = null;
        RaisePropertyChanged(nameof(SelectedLocation));
        IsCreating = true;
        _repositoryName = string.Empty;
        _repositoryPath = string.Empty;
        _isRepositoryEnabled = true;
        _isDefaultRepository = Locations.Count == 0;
        _isPathValidated = false;
        RaiseEditorProperties();
        SetLocalizedStatus(nameof(Resources.RepositoryAdministration_NewInstructions));
    }

    private void ExecuteRequestDelete()
    {
        if (!CanDeleteSelectedLocation)
        {
            return;
        }

        IsDeleteConfirmationVisible = true;
        SetLocalizedStatus(null);
    }

    private void ExecuteSave() => _ = RunOperationAsync(SaveAsync);

    private void ExecuteSelectFolder()
    {
        var service = _application.DialogService?.FileDialogService ?? throw new InvalidOperationException("The WPF file dialog service has not been initialized.");
        var selectedPath = service.SelectFolder(Resources.RepositoryAdministration_FolderDialogTitle, string.IsNullOrWhiteSpace(RepositoryPath) ? null : RepositoryPath);
        if (!string.IsNullOrWhiteSpace(selectedPath)) RepositoryPath = selectedPath;
    }

    private void ExecuteValidate() => _ = RunOperationAsync(ValidateAsync);

    private async Task LoadLocationsAsync(CancellationToken cancellationToken, int? selectedId = null)
    {
        try
        {
            SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Loading));
            var summaries = await _administrationService.GetAllAsync(cancellationToken).ConfigureAwait(true);
            Locations.Clear();
            foreach (var summary in summaries) Locations.Add(new RepositoryLocationItemViewModel(summary.Id, summary.Name, summary.RootPath, summary.IsDefault, summary.IsEnabled, summary.RowVersion));
            _selectedLocation = selectedId.HasValue ? Locations.FirstOrDefault(location => location.Id == selectedId) : Locations.FirstOrDefault(location => location.IsDefault) ?? Locations.FirstOrDefault();
            RaisePropertyChanged(nameof(SelectedLocation));
            IsCreating = false;
            ApplySelection(SelectedLocation);
            SetLocalizedStatus(Locations.Count == 0 ? nameof(Resources.RepositoryAdministration_NoLocations) : null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Canceled)); }
        catch { SetLocalizedStatus(nameof(Resources.RepositoryAdministration_LoadFailed)); }
    }

    private void OnEditorChanged(bool resetPathValidation)
    { if (resetPathValidation) _isPathValidated = false; SetLocalizedStatus(null); RaisePropertyChanged(nameof(IsDirty)); RaiseEditorState(); }

    private void OnPersistenceStateChanged(object? sender, PersistenceOperationStateChangedEventArgs args)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            _ = dispatcher.BeginInvoke(new Action(RaisePersistenceCommandStates));
            return;
        }

        RaisePersistenceCommandStates();
    }

    private void RaisePersistenceCommandStates()
    {
        RaisePropertyChanged(nameof(CanDeleteSelectedLocation));
        _confirmDeleteCommand?.RaiseCanExecuteChanged();
        _requestDeleteCommand?.RaiseCanExecuteChanged();
        _saveCommand?.RaiseCanExecuteChanged();
    }

    private void RaiseDeleteCommandStates()
    {
        _cancelDeleteCommand?.RaiseCanExecuteChanged();
        _confirmDeleteCommand?.RaiseCanExecuteChanged();
        _requestDeleteCommand?.RaiseCanExecuteChanged();
    }

    private void RaiseEditorProperties()
    {
        RaisePropertyChanged(nameof(RepositoryName));
        RaisePropertyChanged(nameof(RepositoryPath));
        RaisePropertyChanged(nameof(IsRepositoryEnabled));
        RaisePropertyChanged(nameof(IsDefaultRepository));
        RaisePropertyChanged(nameof(IsDirty));
        RaiseEditorState();
    }

    private void RaiseEditorState()
    {
        RaisePropertyChanged(nameof(CanChangeRepositoryEnabled));
        RaisePropertyChanged(nameof(CanDeleteSelectedLocation));
        RaisePropertyChanged(nameof(CanSelectLocation));
        RaisePropertyChanged(nameof(DeleteConfirmationRepositoryName));

        _cancelCommand?.RaiseCanExecuteChanged();
        _cancelCreateCommand?.RaiseCanExecuteChanged();
        _discardCommand?.RaiseCanExecuteChanged();
        _newCommand?.RaiseCanExecuteChanged();
        _saveCommand?.RaiseCanExecuteChanged();
        _selectFolderCommand?.RaiseCanExecuteChanged();
        _validateCommand?.RaiseCanExecuteChanged();

        RaiseDeleteCommandStates();
    }

    private async Task RunOperationAsync(Func<CancellationToken, Task> operation)
    {
        if (IsBusy) return;

        using var cancellationSource = CancellationTokenSource.CreateLinkedTokenSource(_applicationStopping);
        _operationCancellationSource = cancellationSource;
        IsBusy = true;

        try
        {
            await operation(cancellationSource.Token).ConfigureAwait(true);
        }
        finally
        {
            _operationCancellationSource = null;
            IsBusy = false;
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            SetLocalizedStatus(IsCreating ? nameof(Resources.RepositoryAdministration_Creating) : nameof(Resources.RepositoryAdministration_Saving));
            if (IsCreating)
            {
                var createResult = await _administrationService.CreateAsync(new RepositoryLocationCreateRequest(RepositoryName.Trim(), RepositoryPath.Trim(), IsRepositoryEnabled, IsDefaultRepository), cancellationToken).ConfigureAwait(true);
                if (createResult.IsSuccess && createResult.Location is not null) { await LoadLocationsAsync(cancellationToken, createResult.Location.Id).ConfigureAwait(true); SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Created)); return; }
                SetLocalizedStatus(createResult.IsDuplicatePath ? nameof(Resources.RepositoryAdministration_DuplicatePath) : createResult.IsUnauthorized ? nameof(Resources.RepositoryAdministration_Unauthorized) : nameof(Resources.RepositoryAdministration_CreateFailed));
                return;
            }

            var selected = SelectedLocation;
            if (selected is null) return;
            var result = await _administrationService.UpdateAsync(new RepositoryLocationUpdateRequest(selected.Id, RepositoryName.Trim(), RepositoryPath.Trim(), IsRepositoryEnabled, IsDefaultRepository, [.. selected.RowVersion]), cancellationToken).ConfigureAwait(true);
            if (result.IsSuccess && result.Location is not null) { await LoadLocationsAsync(cancellationToken, result.Location.Id).ConfigureAwait(true); SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Saved)); return; }
            SetLocalizedStatus(result.IsConflict ? nameof(Resources.RepositoryAdministration_Conflict) : result.IsDuplicatePath ? nameof(Resources.RepositoryAdministration_DuplicatePath) : result.IsInvariantViolation ? nameof(Resources.RepositoryAdministration_DefaultInvariant) : result.IsNotFound ? nameof(Resources.RepositoryAdministration_NotFound) : result.IsUnauthorized ? nameof(Resources.RepositoryAdministration_Unauthorized) : nameof(Resources.RepositoryAdministration_SaveFailed));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Canceled)); }
        catch { SetLocalizedStatus(IsCreating ? nameof(Resources.RepositoryAdministration_CreateFailed) : nameof(Resources.RepositoryAdministration_SaveFailed)); }
    }

    private async Task ValidateAsync(CancellationToken cancellationToken)
    {
        try
        {
            SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Validating));
            var result = await _administrationService.ValidateAsync(RepositoryPath, cancellationToken).ConfigureAwait(true);
            _isPathValidated = result.IsValid;
            if (result.IsValid) { _repositoryPath = result.NormalizedPath ?? RepositoryPath; RaisePropertyChanged(nameof(RepositoryPath)); SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Valid)); RaisePropertyChanged(nameof(IsDirty)); return; }
            SetLocalizedStatus(!result.Exists ? nameof(Resources.RepositoryAdministration_Missing) : !result.IsReadable ? nameof(Resources.RepositoryAdministration_NotReadable) : !result.IsWritable ? nameof(Resources.RepositoryAdministration_NotWritable) : nameof(Resources.RepositoryAdministration_Invalid));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Canceled)); }
        catch { _isPathValidated = false; SetLocalizedStatus(nameof(Resources.RepositoryAdministration_Invalid)); }
        finally { RaiseEditorState(); }
    }
}