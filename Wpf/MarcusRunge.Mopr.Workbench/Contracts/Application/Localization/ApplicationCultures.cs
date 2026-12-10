using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace MarcusRunge.Mopr.Workbench.Contracts.Application.Localization;

/// <summary>
/// Defines the user-interface cultures supported by MOPR.
/// </summary>
public static class ApplicationCultures
{
    public const string English = "en-US";
    public const string German = "de-DE";

    public static IReadOnlyList<ApplicationCultureOption> Supported { get; } =
    [
        new(German, "Deutsch"),
        new(English, "English")
    ];

    public static CultureInfo Create(string cultureName)
    {
        if (string.IsNullOrWhiteSpace(cultureName)) throw new ArgumentException("The culture name must not be empty.", nameof(cultureName));
        var normalizedCultureName = Normalize(cultureName);
        if (normalizedCultureName is null) throw new CultureNotFoundException(nameof(cultureName), cultureName, "The culture is not supported by MOPR.");
        return CultureInfo.GetCultureInfo(normalizedCultureName);
    }

    public static string GetFallbackName(CultureInfo operatingSystemCulture)
    {
        if (operatingSystemCulture is null) throw new ArgumentNullException(nameof(operatingSystemCulture));
        return string.Equals(operatingSystemCulture.TwoLetterISOLanguageName, "de", StringComparison.OrdinalIgnoreCase) ? German : English;
    }

    public static bool IsSupported(string? cultureName) => Normalize(cultureName) is not null;

    public static string? Normalize(string? cultureName)
    {
        if (string.IsNullOrWhiteSpace(cultureName)) return null;
        return cultureName.Trim().ToLowerInvariant() switch
        {
            "de" or "de-de" => German,
            "en" or "en-us" => English,
            _ => null
        };
    }
}
