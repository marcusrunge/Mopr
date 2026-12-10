using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Core.Localization;
using System;
using System.Globalization;
using System.Threading;

namespace MarcusRunge.Mopr.Workbench.Application.Localization;

internal sealed class ApplicationCultureBootstrapper(IUserLocalizationPreferenceStore preferenceStore)
{
    private readonly IUserLocalizationPreferenceStore _preferenceStore = preferenceStore ?? throw new ArgumentNullException(nameof(preferenceStore));

    public ApplicationCultureBootstrapResult ApplyInitialCulture(CancellationToken cancellationToken)
    {
        Exception? loadException = null;
        string? storedCultureName = null;
        try
        {
            storedCultureName = _preferenceStore.LoadCultureNameAsync(cancellationToken).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            loadException = exception;
        }
        var cultureName = ApplicationCultures.Normalize(storedCultureName) ?? ApplicationCultures.GetFallbackName(CultureInfo.InstalledUICulture);
        var culture = ApplicationCultures.Create(cultureName);
        ApplicationCultureApplier.Apply(culture);
        return new ApplicationCultureBootstrapResult(culture, loadException);
    }
}
