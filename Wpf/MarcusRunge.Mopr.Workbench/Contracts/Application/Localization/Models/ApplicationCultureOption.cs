using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;

/// <summary>
/// Represents one user-interface culture supported by MOPR.
/// </summary>
public sealed record ApplicationCultureOption
{
    public ApplicationCultureOption(string cultureName, string displayName)
    {
        if (string.IsNullOrWhiteSpace(cultureName)) throw new ArgumentException("The culture name must not be empty.", nameof(cultureName));
        if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("The display name must not be empty.", nameof(displayName));
        CultureName = cultureName;
        DisplayName = displayName;
    }

    public string CultureName { get; }
    public string DisplayName { get; }
}
