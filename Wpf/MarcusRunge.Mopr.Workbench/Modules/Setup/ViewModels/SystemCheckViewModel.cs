using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using System.Windows;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Core;
using MarcusRunge.Mopr.Workbench.Modules.Setup.Properties;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.SystemCheck;
using MarcusRunge.Mopr.Workbench.Services.Application.Enums;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.SystemCheck;
using Prism.Commands;
using Prism.Mvvm;
using Prism.Navigation;
using Prism.Navigation.Regions;
using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;

namespace MarcusRunge.Mopr.Workbench.Modules.Setup.ViewModels;

/// <summary>
/// Provides the read-only MOPR workstation system check.
/// </summary>
public sealed class SystemCheckViewModel : BindableBase
{
    private readonly CancellationToken _applicationStopping;
    private readonly IRegionManager _regionManager;
    private readonly ISystemCheckService _systemCheckService;
    private readonly IApplicationCultureService _cultureService;
    private SystemCheckResult? _lastResult;
    private string? _statusResourceKey = nameof(Resources.SystemCheck_InitialDescription);
    private CancellationTokenSource? _runCancellationSource;
    private DelegateCommand? _cancelCommand, _openMirasActionsCommand, _runCommand;
    private bool _isMirasActionRequired, _isRunning;
    private string _overallStatusText = Resources.SystemCheck_InitialTitle, _statusText = Resources.SystemCheck_InitialDescription;
    private TimeSpan? _duration;

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemCheckViewModel"/> class.
    /// </summary>
    public SystemCheckViewModel(IApplication application, ILifetimeService lifetimeService, IRegionManager regionManager, IApplicationCultureService cultureService)
    {
        _systemCheckService = (application ?? throw new ArgumentNullException(nameof(application))).SystemCheck ?? throw new InvalidOperationException("The system-check service has not been initialized.");
        ArgumentNullException.ThrowIfNull(lifetimeService);
        _applicationStopping = lifetimeService.ApplicationStopping;
        _regionManager = regionManager ?? throw new ArgumentNullException(nameof(regionManager));
        _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
        _overallStatusText = Localize(nameof(Resources.SystemCheck_InitialTitle));
        _statusText = Localize(nameof(Resources.SystemCheck_InitialDescription));
        WeakEventManager<IApplicationCultureService, ApplicationCultureChangedEventArgs>.AddHandler(_cultureService, nameof(IApplicationCultureService.CultureChanged), OnCultureChanged);
    }

    public DelegateCommand CancelCommand => _cancelCommand ??= new DelegateCommand(ExecuteCancel, () => IsRunning);

    public TimeSpan? Duration { get => _duration; private set { if (SetProperty(ref _duration, value)) RaisePropertyChanged(nameof(DurationDisplayText)); } }
    public string DurationDisplayText => Duration is TimeSpan duration ? string.Format(_cultureService.CurrentCulture, Localize(nameof(Resources.SystemCheck_DurationFormat)), duration.ToString(@"hh\:mm\:ss\.fff", _cultureService.CurrentCulture)) : string.Empty;

    public bool HasResult => Sections.Count > 0;

    public bool IsMirasActionRequired
    {
        get => _isMirasActionRequired;
        private set
        {
            if (!SetProperty(ref _isMirasActionRequired, value)) return;
            _openMirasActionsCommand?.RaiseCanExecuteChanged();
        }
    }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (!SetProperty(ref _isRunning, value)) return;
            _cancelCommand?.RaiseCanExecuteChanged();
            _openMirasActionsCommand?.RaiseCanExecuteChanged();
            _runCommand?.RaiseCanExecuteChanged();
        }
    }

    public string OverallStatusText { get => _overallStatusText; private set => SetProperty(ref _overallStatusText, value); }

    public DelegateCommand OpenMirasActionsCommand => _openMirasActionsCommand ??= new DelegateCommand(ExecuteOpenMirasActions, () => IsMirasActionRequired && !IsRunning);

    public DelegateCommand RunCommand => _runCommand ??= new DelegateCommand(() => _ = RunAsync(), () => !IsRunning);

    public ObservableCollection<SystemCheckSectionViewModel> Sections { get; } = [];

    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }

    private void ApplyResult(SystemCheckResult result)
    {
        _lastResult = result;
        RebuildSectionDisplay(result);
        IsMirasActionRequired = result.Repository.Status == SystemCheckSectionStatus.ActionRequired;
        OverallStatusText = GetOverallStatusText(result);
        Duration = result.Duration;
        RaisePropertyChanged(nameof(HasResult));
    }

    private string Localize(string key) => Resources.ResourceManager.GetString(key, _cultureService.CurrentCulture) ?? throw new InvalidOperationException($"The system-check resource '{key}' is missing.");

    private void SetLocalizedStatus(string key)
    {
        _statusResourceKey = key;
        StatusText = Localize(key);
    }

    private void RebuildSectionDisplay(SystemCheckResult result)
    {
        Sections.Clear();
        Sections.Add(new SystemCheckSectionViewModel(Localize(nameof(Resources.SystemCheck_Database)), result.Database, _cultureService.CurrentCulture));
        Sections.Add(new SystemCheckSectionViewModel(Localize(nameof(Resources.SystemCheck_Persistence)), result.Persistence, _cultureService.CurrentCulture));
        Sections.Add(new SystemCheckSectionViewModel(Localize(nameof(Resources.SystemCheck_Repository)), result.Repository, _cultureService.CurrentCulture));
        RaisePropertyChanged(nameof(HasResult));
    }

    private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
    {
        // Only rebuild display data. A language change must never rerun database or repository checks.
        if (_lastResult is { } result)
        {
            RebuildSectionDisplay(result);
            OverallStatusText = GetOverallStatusText(result);
        }
        else if (!IsRunning) OverallStatusText = Localize(nameof(Resources.SystemCheck_InitialTitle));
        if (_statusResourceKey is not null) StatusText = Localize(_statusResourceKey);
        RaisePropertyChanged(nameof(DurationDisplayText));
    }

    private void ExecuteCancel() => _runCancellationSource?.Cancel();

    private void ExecuteOpenMirasActions()
    {
        var parameters = new NavigationParameters { { NavigationParameterNames.MirasAdministrativeContext, true } };
        _regionManager.RequestNavigate(RegionNames.ContentRegion, NavigationNames.MirasActionRequired, parameters);
    }

    private string GetOverallStatusText(SystemCheckResult result)
    {
        if (result.IsSuccessful) return Localize(nameof(Resources.SystemCheck_OverallPassed));
        return result.Status switch
        {
            SystemCheckSectionStatus.ActionRequired => Localize(nameof(Resources.SystemCheck_OverallActionRequired)),
            SystemCheckSectionStatus.Warning => Localize(nameof(Resources.SystemCheck_OverallWarning)),
            SystemCheckSectionStatus.Notice => Localize(nameof(Resources.SystemCheck_OverallNotice)),
            SystemCheckSectionStatus.Unavailable => Localize(nameof(Resources.SystemCheck_OverallUnavailable)),
            SystemCheckSectionStatus.Canceled => Localize(nameof(Resources.SystemCheck_Canceled)),
            _ => Localize(nameof(Resources.SystemCheck_OverallFailed))
        };
    }

    private async Task RunAsync()
    {
        if (IsRunning) return;
        using var cancellationSource = CancellationTokenSource.CreateLinkedTokenSource(_applicationStopping);
        _runCancellationSource = cancellationSource;
        try
        {
            IsRunning = true;
            SetLocalizedStatus(nameof(Resources.SystemCheck_Running));
            OverallStatusText = string.Empty;
            _lastResult = null;
            Duration = null;
            IsMirasActionRequired = false;
            Sections.Clear();
            RaisePropertyChanged(nameof(HasResult));
            var result = await _systemCheckService.RunAsync(cancellationSource.Token).ConfigureAwait(true);
            ApplyResult(result);
            SetLocalizedStatus(nameof(Resources.SystemCheck_Completed));
        }
        catch (OperationCanceledException) when (cancellationSource.IsCancellationRequested)
        {
            SetLocalizedStatus(nameof(Resources.SystemCheck_Canceled));
        }
        catch
        {
            SetLocalizedStatus(nameof(Resources.SystemCheck_RunFailed));
        }
        finally
        {
            if (ReferenceEquals(_runCancellationSource, cancellationSource)) _runCancellationSource = null;
            IsRunning = false;
        }
    }
}
