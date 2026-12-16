using MirasResources = MarcusRunge.Mopr.Workbench.Services.Miras.Properties.Resources;
using ApplicationResources = MarcusRunge.Mopr.Workbench.Services.Application.Properties.Resources;
using SetupResources = MarcusRunge.Mopr.Workbench.Modules.Setup.Properties.Resources;
using MarcusRunge.Mopr.Workbench.Services.Application.Enums;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.SystemCheck;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Modules.Setup.ViewModels;

/// <summary>
/// Represents one user-oriented system-check section in the administration view.
/// </summary>
public sealed class SystemCheckSectionViewModel
{
    private readonly CultureInfo _culture;

    public SystemCheckSectionViewModel(string title, SystemCheckSectionResult result, CultureInfo? culture = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(result);
        _culture = culture ?? CultureInfo.CurrentUICulture;
        Title = title;
        Status = result.Status;
        Summary = result.SummaryResourceKey is null ? result.Summary : Localize(result.SummaryResourceKey);
        Details = result.DisplayDetails.Count > 0 ? [.. result.DisplayDetails.Select(message => FormatDisplayMessage(message))] : result.Details;
        ScannedItemsDisplayText = result.ScannedItems is int count ? string.Format(_culture, SetupResources.ResourceManager.GetString(nameof(SetupResources.SystemCheck_ScannedItemsFormat), _culture) ?? throw new InvalidOperationException("Missing scanned-items resource."), count) : string.Empty;
        ScannedItems = result.ScannedItems;
    }

    public IReadOnlyList<string> Details { get; }

    public bool HasDetails => Details.Count > 0;

    public bool HasScannedItems => ScannedItems.HasValue;

    public int? ScannedItems { get; }

    public string ScannedItemsDisplayText { get; }

    public SystemCheckSectionStatus Status { get; }

    public string StatusText => TypeDescriptor.GetConverter(typeof(SystemCheckSectionStatus)).ConvertToString(context: null, _culture, Status) ?? Status.ToString();

    public string Summary { get; }

    public string Title { get; }

    private string FormatDisplayMessage(SystemCheckDisplayMessage message)
    {
        if (message.ResourceKey is null) return message.LiteralText ?? string.Empty;
        var manager = message.IsMirasResource ? MirasResources.ResourceManager : ApplicationResources.ResourceManager;
        var format = manager.GetString(message.ResourceKey, _culture) ?? throw new InvalidOperationException($"The system-check resource '{message.ResourceKey}' is missing.");
        return string.Format(_culture, format, message.Arguments.ToArray());
    }

    private string Localize(string key) => ApplicationResources.ResourceManager.GetString(key, _culture) ?? throw new InvalidOperationException($"The system-check resource '{key}' is missing.");
}