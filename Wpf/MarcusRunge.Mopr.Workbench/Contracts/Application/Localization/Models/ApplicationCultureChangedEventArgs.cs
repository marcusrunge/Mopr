using System.Globalization;

namespace MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;

/// <summary>
/// Provides the previous and current cultures after a completed MOPR culture change.
/// </summary>
public sealed class ApplicationCultureChangedEventArgs(CultureInfo previousCulture, CultureInfo currentCulture) : EventArgs
{
    /// <summary>
    /// Gets the current culture.
    /// </summary>
    public CultureInfo CurrentCulture { get; } = currentCulture ?? throw new ArgumentNullException(nameof(currentCulture));

    /// <summary>
    /// Gets the previous culture.
    /// </summary>
    public CultureInfo PreviousCulture { get; } = previousCulture ?? throw new ArgumentNullException(nameof(previousCulture));
}