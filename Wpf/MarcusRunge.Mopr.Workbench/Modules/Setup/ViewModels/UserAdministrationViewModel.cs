using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using System.Windows;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Modules.Setup.Properties;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.UserAdministration;
using MarcusRunge.Mopr.Workbench.Services.Application.Enums;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.UserAdministration;
using Prism.Commands;
using Prism.Mvvm;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MarcusRunge.Mopr.Workbench.Modules.Setup.ViewModels;

/// <summary>
/// Provides MOPR user discovery, creation, editing, activation management, and persistence.
/// </summary>
public sealed class UserAdministrationViewModel : BindableBase
{
    private readonly IUserAdministrationService _administrationService;
    private readonly IApplicationCultureService _cultureService;
    private readonly IPersistenceOperationState? _persistenceState;
    private string? _statusResourceKey;
    private readonly CancellationToken _applicationStopping;
    private string _academicTitle = string.Empty, _firstName = string.Empty, _lastName = string.Empty, _loginName = string.Empty, _middleName = string.Empty, _personnelNumber = string.Empty, _securityIdentifier = string.Empty, _shortName = string.Empty, _statusText = string.Empty, _suffix = string.Empty;
    private DelegateCommand? _beginRemoveCommand, _cancelCreateCommand, _cancelRemoveCommand, _confirmRemoveCommand, _discardCommand, _newCommand, _reloadCommand, _saveCommand;
    private bool _isActive, _isBusy, _isCreating, _isRemoveConfirmationVisible;
    private UserAdministrationItemViewModel? _creationPreview, _selectedUser, _selectionBeforeCreate;

    /// <summary>
    /// Initializes a new instance of the <see cref="UserAdministrationViewModel"/> class.
    /// </summary>
    public UserAdministrationViewModel(IApplication application, ILifetimeService lifetimeService, IApplicationCultureService cultureService)
    {
        _administrationService = (application ?? throw new ArgumentNullException(nameof(application))).UserAdministration ?? throw new InvalidOperationException("The user-administration service has not been initialized.");
        ArgumentNullException.ThrowIfNull(lifetimeService);
        _applicationStopping = lifetimeService.ApplicationStopping;
        _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
        _persistenceState = application.PersistenceOperationState;
        if (_persistenceState is not null) WeakEventManager<IPersistenceOperationState, PersistenceOperationStateChangedEventArgs>.AddHandler(_persistenceState, nameof(IPersistenceOperationState.StateChanged), OnPersistenceStateChanged);
        WeakEventManager<IApplicationCultureService, ApplicationCultureChangedEventArgs>.AddHandler(_cultureService, nameof(IApplicationCultureService.CultureChanged), OnCultureChanged);
        _ = LoadUsersAsync(_applicationStopping);
    }

    public string AcademicTitle
    { get => _academicTitle; set { if (!SetProperty(ref _academicTitle, value ?? string.Empty)) return; OnEditorChanged(); } }
    public bool CanChangeActivation => IsEditorEnabled && (IsCreating || SelectedUser is { IsCurrentUser: false });
    public DelegateCommand BeginRemoveCommand => _beginRemoveCommand ??= new DelegateCommand(ExecuteBeginRemove, CanBeginRemove);
    public DelegateCommand CancelRemoveCommand => _cancelRemoveCommand ??= new DelegateCommand(ExecuteCancelRemove, () => !IsBusy && IsRemoveConfirmationVisible);
    public bool CanRemoveSelectedUser => !IsBusy && _persistenceState?.IsBusy != true && !IsCreating && !IsDirty && SelectedUser is { IsPreview: false, IsSystemUser: false, IsCurrentUser: false };
    public bool CanSelectUser => !IsBusy && !IsCreating && !IsDirty;
    public DelegateCommand CancelCreateCommand => _cancelCreateCommand ??= new DelegateCommand(ExecuteCancelCreate, () => !IsBusy && IsCreating);
    public DelegateCommand DiscardCommand => _discardCommand ??= new DelegateCommand(ExecuteDiscard, () => !IsBusy && !IsCreating && IsDirty);
    public DelegateCommand ConfirmRemoveCommand => _confirmRemoveCommand ??= new DelegateCommand(() => _ = RemoveAsync(_applicationStopping), () => !IsBusy && IsRemoveConfirmationVisible && CanRemoveSelectedUser);
    public string FirstName
    { get => _firstName; set { if (!SetProperty(ref _firstName, value ?? string.Empty)) return; OnEditorChanged(); } }
    public bool HasEditorContext => IsCreating || SelectedUser is not null;
    public bool HasSelectedUser => SelectedUser is not null;
    public bool IsActive
    { get => _isActive; set { if (!IsCreating && SelectedUser?.IsCurrentUser == true && !value || !SetProperty(ref _isActive, value)) return; OnEditorChanged(); } }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (!SetProperty(ref _isBusy, value)) return;
            RaiseEditorState();
        }
    }

    public bool IsCreating
    {
        get => _isCreating;
        private set
        {
            if (!SetProperty(ref _isCreating, value)) return;
            RaisePropertyChanged(nameof(HasEditorContext));
            RaiseEditorState();
        }
    }

    public bool IsRemoveConfirmationVisible
    {
        get => _isRemoveConfirmationVisible;
        private set
        {
            if (!SetProperty(ref _isRemoveConfirmationVisible, value)) return;
            RaiseCommandStates();
        }
    }

    public bool IsDirty => IsCreating ? !string.IsNullOrWhiteSpace(LoginName) || !string.IsNullOrWhiteSpace(FirstName) || !string.IsNullOrWhiteSpace(MiddleName) || !string.IsNullOrWhiteSpace(LastName) || !string.IsNullOrWhiteSpace(ShortName) || !string.IsNullOrWhiteSpace(AcademicTitle) || !string.IsNullOrWhiteSpace(Suffix) || !string.IsNullOrWhiteSpace(PersonnelNumber) || !string.IsNullOrWhiteSpace(SecurityIdentifier) || !IsActive : SelectedUser is not null && (!string.Equals(AcademicTitle.Trim(), SelectedUser.AcademicTitle, StringComparison.Ordinal) || !string.Equals(FirstName.Trim(), SelectedUser.FirstName, StringComparison.Ordinal) || !string.Equals(MiddleName.Trim(), SelectedUser.MiddleName, StringComparison.Ordinal) || !string.Equals(LastName.Trim(), SelectedUser.LastName, StringComparison.Ordinal) || !string.Equals(Suffix.Trim(), SelectedUser.Suffix, StringComparison.Ordinal) || !string.Equals(ShortName.Trim(), SelectedUser.ShortName, StringComparison.Ordinal) || !string.Equals(PersonnelNumber.Trim(), SelectedUser.PersonnelNumber, StringComparison.OrdinalIgnoreCase) || !string.Equals(LoginName.Trim(), SelectedUser.LoginName, StringComparison.OrdinalIgnoreCase) || !string.Equals(SecurityIdentifier.Trim(), SelectedUser.SecurityIdentifier, StringComparison.OrdinalIgnoreCase) || IsActive != SelectedUser.IsActive);
    public bool IsEditorEnabled => !IsBusy && (IsCreating || SelectedUser is { IsSystemUser: false });
    public string LastName
    { get => _lastName; set { if (!SetProperty(ref _lastName, value ?? string.Empty)) return; OnEditorChanged(); } }
    public string LoginName
    { get => _loginName; set { if (!SetProperty(ref _loginName, value ?? string.Empty)) return; OnEditorChanged(); } }
    public string MiddleName
    { get => _middleName; set { if (!SetProperty(ref _middleName, value ?? string.Empty)) return; OnEditorChanged(); } }
    public DelegateCommand NewCommand => _newCommand ??= new DelegateCommand(ExecuteNew, () => !IsBusy && !IsCreating && !IsDirty);
    public string PersonnelNumber
    { get => _personnelNumber; set { if (!SetProperty(ref _personnelNumber, value ?? string.Empty)) return; OnEditorChanged(); } }
    public DelegateCommand ReloadCommand => _reloadCommand ??= new DelegateCommand(ExecuteReload, () => !IsBusy && _persistenceState?.IsBusy != true && !IsCreating && !IsDirty);
    public DelegateCommand SaveCommand => _saveCommand ??= new DelegateCommand(ExecuteSave, CanSave);
    public string SecurityIdentifier
    { get => _securityIdentifier; set { if (!SetProperty(ref _securityIdentifier, value ?? string.Empty)) return; OnEditorChanged(); } }

    public UserAdministrationItemViewModel? SelectedUser
    {
        get => _selectedUser;
        set
        {
            if (IsCreating || IsDirty || !SetProperty(ref _selectedUser, value)) return;
            IsRemoveConfirmationVisible = false;
            ApplySelection(value);
        }
    }

    public string ShortName
    { get => _shortName; set { if (!SetProperty(ref _shortName, value ?? string.Empty)) return; OnEditorChanged(); } }
    public string StatusText { get => _statusText; private set { _statusResourceKey = null; SetProperty(ref _statusText, value); } }
    public string Suffix
    { get => _suffix; set { if (!SetProperty(ref _suffix, value ?? string.Empty)) return; OnEditorChanged(); } }
    public ObservableCollection<UserAdministrationItemViewModel> Users { get; } = [];

    private void ApplySelection(UserAdministrationItemViewModel? user)
    {
        _academicTitle = user?.AcademicTitle ?? string.Empty;
        _firstName = user?.FirstName ?? string.Empty;
        _middleName = user?.MiddleName ?? string.Empty;
        _lastName = user?.LastName ?? string.Empty;
        _suffix = user?.Suffix ?? string.Empty;
        _shortName = user?.ShortName ?? string.Empty;
        _personnelNumber = user?.PersonnelNumber ?? string.Empty;
        _loginName = user?.LoginName ?? string.Empty;
        _securityIdentifier = user?.SecurityIdentifier ?? string.Empty;
        _isActive = user?.IsActive ?? false;
        RaiseEditorProperties();
        StatusText = string.Empty;
    }

    private bool CanSave() => !IsBusy && _persistenceState?.IsBusy != true && IsEditorEnabled && (IsCreating || IsDirty) && !string.IsNullOrWhiteSpace(LoginName) && !string.IsNullOrWhiteSpace(FirstName) && !string.IsNullOrWhiteSpace(LastName) && !string.IsNullOrWhiteSpace(ShortName) && (IsCreating || SelectedUser?.IsCurrentUser != true || IsActive);

    private bool CanBeginRemove() => CanRemoveSelectedUser;

    private void ExecuteBeginRemove()
    {
        if (!CanRemoveSelectedUser) return;
        IsRemoveConfirmationVisible = true;
        StatusText = string.Empty;
    }

    private void ExecuteCancelRemove()
    {
        IsRemoveConfirmationVisible = false;
        SetLocalizedStatus(nameof(Resources.UserAdministration_RemovalCanceled));
    }

    private void ExecuteCancelCreate()
    {
        RemoveCreationPreview();
        IsCreating = false;
        var user = _selectionBeforeCreate is not null && Users.Contains(_selectionBeforeCreate) ? _selectionBeforeCreate : Users.FirstOrDefault(item => item.IsCurrentUser) ?? Users.FirstOrDefault();
        _selectionBeforeCreate = null;
        _selectedUser = user;
        RaisePropertyChanged(nameof(SelectedUser));
        ApplySelection(user);
        SetLocalizedStatus(nameof(Resources.UserAdministration_CreationCanceled));
    }

    private void ExecuteDiscard()
    {
        ApplySelection(SelectedUser);
        SetLocalizedStatus(nameof(Resources.UserAdministration_ChangesDiscarded));
    }

    private void ExecuteNew()
    {
        _selectionBeforeCreate = SelectedUser;
        IsCreating = true;
        _academicTitle = _firstName = _lastName = _loginName = _middleName = _personnelNumber = _securityIdentifier = _shortName = _suffix = string.Empty;
        _isActive = true;
        _creationPreview = new UserAdministrationItemViewModel(0, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, isActive: true, isCurrentUser: false, string.Empty, string.Empty, string.Empty, string.Empty, [], isPreview: true);
        Users.Add(_creationPreview);
        _selectedUser = _creationPreview;
        RaisePropertyChanged(nameof(SelectedUser));
        RaiseEditorProperties();
        SetLocalizedStatus(nameof(Resources.UserAdministration_NewInstructions));
    }

    private void ExecuteReload()
    {
        if (IsBusy || _persistenceState?.IsBusy == true) return;
        _ = LoadUsersAsync(_applicationStopping, SelectedUser?.Id);
    }

    private async void ExecuteSave() => await SaveAsync(_applicationStopping);

    private string Localize(string key) => Resources.ResourceManager.GetString(key, _cultureService.CurrentCulture) ?? throw new InvalidOperationException($"Missing user-administration resource '{key}'.");

    private void SetLocalizedStatus(string key)
    {
        _statusResourceKey = key;
        SetProperty(ref _statusText, Localize(key), nameof(StatusText));
    }

    private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
    {
        // Reproject only the visible status. Do not modify editor fields or execute administration commands.
        if (_statusResourceKey is not null) SetProperty(ref _statusText, Localize(_statusResourceKey), nameof(StatusText));
    }

    private static string GetCreateStatusText(UserAdministrationCreateStatus status) => status switch
    {
        UserAdministrationCreateStatus.SystemUserReserved => nameof(Resources.UserAdministration_SystemUserReserved),
        UserAdministrationCreateStatus.DuplicateLoginName => nameof(Resources.UserAdministration_DuplicateLoginName),
        UserAdministrationCreateStatus.DuplicateSecurityIdentifier => nameof(Resources.UserAdministration_DuplicateSecurityIdentifier),
        UserAdministrationCreateStatus.DuplicatePersonnelNumber => nameof(Resources.UserAdministration_DuplicatePersonnelNumber),
        UserAdministrationCreateStatus.Unauthorized => nameof(Resources.UserAdministration_Unauthorized),
        UserAdministrationCreateStatus.ValidationFailed => nameof(Resources.UserAdministration_ValidationFailed),
        UserAdministrationCreateStatus.Conflict => nameof(Resources.UserAdministration_CreateConflict),
        UserAdministrationCreateStatus.Failed or UserAdministrationCreateStatus.NotStarted or UserAdministrationCreateStatus.Completed or _ => nameof(Resources.UserAdministration_CreateFailed)
    };

    private static string GetUpdateStatusText(UserAdministrationUpdateStatus status) => status switch
    {
        UserAdministrationUpdateStatus.NotFound => nameof(Resources.UserAdministration_NotFound),
        UserAdministrationUpdateStatus.Conflict => nameof(Resources.UserAdministration_Conflict),
        UserAdministrationUpdateStatus.SystemUserProtected => nameof(Resources.UserAdministration_SystemUserProtected),
        UserAdministrationUpdateStatus.SelfDeactivationNotAllowed => nameof(Resources.UserAdministration_SelfDeactivationNotAllowed),
        UserAdministrationUpdateStatus.SelfModificationNotAllowed => nameof(Resources.UserAdministration_SelfModificationNotAllowed),
        UserAdministrationUpdateStatus.DuplicateLoginName => nameof(Resources.UserAdministration_DuplicateLoginName),
        UserAdministrationUpdateStatus.DuplicateSecurityIdentifier => nameof(Resources.UserAdministration_DuplicateSecurityIdentifier),
        UserAdministrationUpdateStatus.DuplicatePersonnelNumber => nameof(Resources.UserAdministration_DuplicatePersonnelNumber),
        UserAdministrationUpdateStatus.Unauthorized => nameof(Resources.UserAdministration_Unauthorized),
        UserAdministrationUpdateStatus.ValidationFailed => nameof(Resources.UserAdministration_ValidationFailed),
        UserAdministrationUpdateStatus.Failed or UserAdministrationUpdateStatus.NotStarted or UserAdministrationUpdateStatus.Completed or _ => nameof(Resources.UserAdministration_SaveFailed)
    };

    private async Task LoadUsersAsync(CancellationToken cancellationToken, int? selectedUserId = null)
    {
        try
        {
            IsBusy = true;
            SetLocalizedStatus(nameof(Resources.UserAdministration_Loading));
            var summaries = await _administrationService.GetAllAsync(cancellationToken).ConfigureAwait(true);
            Users.Clear();
            _creationPreview = null;
            _selectionBeforeCreate = null;
            foreach (var user in summaries) Users.Add(Map(user));
            _selectedUser = selectedUserId.HasValue ? Users.FirstOrDefault(user => user.Id == selectedUserId) : Users.FirstOrDefault(user => user.IsCurrentUser) ?? Users.FirstOrDefault();
            RaisePropertyChanged(nameof(SelectedUser));
            IsRemoveConfirmationVisible = false;
            IsCreating = false;
            ApplySelection(_selectedUser);
            if (Users.Count == 0) SetLocalizedStatus(nameof(Resources.UserAdministration_NoUsers)); else StatusText = string.Empty;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { SetLocalizedStatus(nameof(Resources.UserAdministration_Canceled)); }
        catch { SetLocalizedStatus(nameof(Resources.UserAdministration_LoadFailed)); }
        finally { IsBusy = false; }
    }

    private static UserAdministrationItemViewModel Map(UserAdministrationSummary user) => new(user.Id, user.LoginName, user.FirstName, user.MiddleName, user.LastName, user.ShortName, user.IsActive, user.IsCurrentUser, user.AcademicTitle, user.Suffix, user.PersonnelNumber, user.SecurityIdentifier, user.RowVersion);

    private static string? NormalizeOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void OnEditorChanged()
    {
        IsRemoveConfirmationVisible = false;
        StatusText = string.Empty;
        UpdateCreationPreview();
        RaisePropertyChanged(nameof(IsDirty));
        RaisePropertyChanged(nameof(CanSelectUser));
        RaiseCommandStates();
    }

    private void RemoveCreationPreview()
    {
        if (_creationPreview is not null) Users.Remove(_creationPreview);
        _creationPreview = null;
    }

    private void UpdateCreationPreview() => _creationPreview?.UpdatePreview(LoginName, FirstName, MiddleName, LastName, ShortName, IsActive, AcademicTitle, Suffix, PersonnelNumber, SecurityIdentifier);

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
        RaisePropertyChanged(nameof(CanRemoveSelectedUser));
        _beginRemoveCommand?.RaiseCanExecuteChanged();
        _confirmRemoveCommand?.RaiseCanExecuteChanged();
        _reloadCommand?.RaiseCanExecuteChanged();
        _saveCommand?.RaiseCanExecuteChanged();
    }

    private void RaiseCommandStates()
    {
        _beginRemoveCommand?.RaiseCanExecuteChanged();
        _cancelCreateCommand?.RaiseCanExecuteChanged();
        _cancelRemoveCommand?.RaiseCanExecuteChanged();
        _confirmRemoveCommand?.RaiseCanExecuteChanged();
        _discardCommand?.RaiseCanExecuteChanged();
        _newCommand?.RaiseCanExecuteChanged();
        _reloadCommand?.RaiseCanExecuteChanged();
        _saveCommand?.RaiseCanExecuteChanged();
    }

    private void RaiseEditorProperties()
    {
        RaisePropertyChanged(nameof(AcademicTitle));
        RaisePropertyChanged(nameof(FirstName));
        RaisePropertyChanged(nameof(MiddleName));
        RaisePropertyChanged(nameof(LastName));
        RaisePropertyChanged(nameof(Suffix));
        RaisePropertyChanged(nameof(ShortName));
        RaisePropertyChanged(nameof(PersonnelNumber));
        RaisePropertyChanged(nameof(LoginName));
        RaisePropertyChanged(nameof(SecurityIdentifier));
        RaisePropertyChanged(nameof(IsActive));
        RaisePropertyChanged(nameof(HasSelectedUser));
        RaisePropertyChanged(nameof(HasEditorContext));
        RaiseEditorState();
    }

    private void RaiseEditorState()
    {
        RaisePropertyChanged(nameof(IsDirty));
        RaisePropertyChanged(nameof(IsEditorEnabled));
        RaisePropertyChanged(nameof(CanChangeActivation));
        RaisePropertyChanged(nameof(CanRemoveSelectedUser));
        RaisePropertyChanged(nameof(CanSelectUser));
        RaiseCommandStates();
    }

    private static string GetDeleteStatusText(UserAdministrationDeleteStatus status) => status switch
    {
        UserAdministrationDeleteStatus.NotFound => nameof(Resources.UserAdministration_NotFound),
        UserAdministrationDeleteStatus.Conflict => nameof(Resources.UserAdministration_DeleteConflict),
        UserAdministrationDeleteStatus.SystemUserProtected => nameof(Resources.UserAdministration_SystemUserProtected),
        UserAdministrationDeleteStatus.CurrentUserProtected => nameof(Resources.UserAdministration_CurrentUserProtected),
        UserAdministrationDeleteStatus.InUse => nameof(Resources.UserAdministration_InUse),
        UserAdministrationDeleteStatus.Unauthorized => nameof(Resources.UserAdministration_Unauthorized),
        UserAdministrationDeleteStatus.ValidationFailed => nameof(Resources.UserAdministration_ValidationFailed),
        UserAdministrationDeleteStatus.Failed or UserAdministrationDeleteStatus.NotStarted or UserAdministrationDeleteStatus.Completed or _ => nameof(Resources.UserAdministration_DeleteFailed)
    };

    private async Task RemoveAsync(CancellationToken cancellationToken)
    {
        var selectedUser = SelectedUser;
        if (selectedUser is null || !CanRemoveSelectedUser) return;

        try
        {
            IsBusy = true;
            SetLocalizedStatus(nameof(Resources.UserAdministration_Deleting));
            var result = await _administrationService.DeleteAsync(new UserAdministrationDeleteRequest(selectedUser.Id, [.. selectedUser.RowVersion]), cancellationToken).ConfigureAwait(true);
            if (!result.IsSuccess) { SetLocalizedStatus(GetDeleteStatusText(result.Status)); return; }
            IsRemoveConfirmationVisible = false;
            await LoadUsersAsync(cancellationToken).ConfigureAwait(true);
            SetLocalizedStatus(nameof(Resources.UserAdministration_Deleted));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { SetLocalizedStatus(nameof(Resources.UserAdministration_Canceled)); }
        catch { SetLocalizedStatus(nameof(Resources.UserAdministration_DeleteFailed)); }
        finally { IsBusy = false; }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            IsBusy = true;

            if (IsCreating)
            {
                SetLocalizedStatus(nameof(Resources.UserAdministration_Creating));
                var createRequest = new UserAdministrationCreateRequest(LoginName.Trim(), FirstName.Trim(), NormalizeOptional(MiddleName), LastName.Trim(), ShortName.Trim(), NormalizeOptional(AcademicTitle), NormalizeOptional(Suffix), NormalizeOptional(PersonnelNumber), NormalizeOptional(SecurityIdentifier), IsActive);
                var createResult = await _administrationService.CreateAsync(createRequest, cancellationToken).ConfigureAwait(true);
                if (!createResult.IsSuccess || createResult.User is null) { SetLocalizedStatus(GetCreateStatusText(createResult.Status)); return; }
                await LoadUsersAsync(cancellationToken, createResult.User.Id).ConfigureAwait(true);
                SetLocalizedStatus(nameof(Resources.UserAdministration_Created));
                return;
            }

            var selectedUser = SelectedUser;
            if (selectedUser is null) return;

            SetLocalizedStatus(nameof(Resources.UserAdministration_Saving));
            var updateRequest = new UserAdministrationUpdateRequest(selectedUser.Id, LoginName.Trim(), FirstName.Trim(), NormalizeOptional(MiddleName), LastName.Trim(), ShortName.Trim(), NormalizeOptional(AcademicTitle), NormalizeOptional(Suffix), NormalizeOptional(PersonnelNumber), NormalizeOptional(SecurityIdentifier), IsActive, [.. selectedUser.RowVersion]);
            var updateResult = await _administrationService.UpdateAsync(updateRequest, cancellationToken).ConfigureAwait(true);
            if (!updateResult.IsSuccess || updateResult.User is null) { SetLocalizedStatus(GetUpdateStatusText(updateResult.Status)); return; }
            await LoadUsersAsync(cancellationToken, updateResult.User.Id).ConfigureAwait(true);
            SetLocalizedStatus(nameof(Resources.UserAdministration_Saved));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { SetLocalizedStatus(nameof(Resources.UserAdministration_Canceled)); }
        catch { SetLocalizedStatus(IsCreating ? nameof(Resources.UserAdministration_CreateFailed) : nameof(Resources.UserAdministration_SaveFailed)); }
        finally { IsBusy = false; }
    }
}