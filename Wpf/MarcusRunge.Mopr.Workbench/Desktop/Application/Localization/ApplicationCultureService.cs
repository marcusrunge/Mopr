using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Core.Localization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using WpfApplication = System.Windows.Application;

namespace MarcusRunge.Mopr.Workbench.Application.Localization;

internal sealed class ApplicationCultureService : IApplicationCultureService
{
    private readonly SemaphoreSlim _transition = new(1, 1);
    private readonly IUserLocalizationPreferenceStore _preferenceStore;
    private CultureInfo _currentCulture;

    public ApplicationCultureService(IUserLocalizationPreferenceStore preferenceStore, CultureInfo initialCulture)
    {
        _preferenceStore = preferenceStore ?? throw new ArgumentNullException(nameof(preferenceStore));
        _currentCulture = initialCulture ?? throw new ArgumentNullException(nameof(initialCulture));
    }

    public event EventHandler<ApplicationCultureChangedEventArgs>? CultureChanged;
    public CultureInfo CurrentCulture => _currentCulture;
    public IReadOnlyList<ApplicationCultureOption> SupportedCultures => ApplicationCultures.Supported;
    public bool IsSupported(string cultureName) => ApplicationCultures.IsSupported(cultureName);

    public async Task ChangeCultureAsync(string cultureName, CancellationToken cancellationToken)
    {
        var targetCulture = ApplicationCultures.Create(cultureName);
        await _transition.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (string.Equals(_currentCulture.Name, targetCulture.Name, StringComparison.OrdinalIgnoreCase)) return;
            var dispatcher = WpfApplication.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.CheckAccess()) Apply(targetCulture);
            else await dispatcher.InvokeAsync(() => Apply(targetCulture), System.Windows.Threading.DispatcherPriority.Send, cancellationToken).Task.ConfigureAwait(false);
            await _preferenceStore.SaveCultureNameAsync(targetCulture.Name, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _transition.Release();
        }
    }

    private void Apply(CultureInfo targetCulture)
    {
        var previousCulture = _currentCulture;
        ApplicationCultureApplier.Apply(targetCulture);
        _currentCulture = targetCulture;
        CultureChanged?.Invoke(this, new ApplicationCultureChangedEventArgs(previousCulture, targetCulture));
    }
}
