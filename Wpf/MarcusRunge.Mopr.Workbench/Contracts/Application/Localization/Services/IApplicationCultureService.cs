using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;

/// <summary>
/// Controls the process-wide MOPR user-interface and formatting culture.
/// </summary>
public interface IApplicationCultureService
{
    event EventHandler<ApplicationCultureChangedEventArgs>? CultureChanged;
    CultureInfo CurrentCulture { get; }
    IReadOnlyList<ApplicationCultureOption> SupportedCultures { get; }
    Task ChangeCultureAsync(string cultureName, CancellationToken cancellationToken);
    bool IsSupported(string cultureName);
}
