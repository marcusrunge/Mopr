using System;
using System.Globalization;

namespace MarcusRunge.Mopr.Workbench.Core.Localization;

/// <summary>
/// Applies one validated culture consistently to the process and current thread.
/// </summary>
public static class ApplicationCultureApplier
{
    public static void Apply(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
