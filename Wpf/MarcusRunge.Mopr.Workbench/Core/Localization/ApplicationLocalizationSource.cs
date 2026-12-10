using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using Prism.Mvvm;
using System;
using System.Globalization;
using System.Windows.Markup;

namespace MarcusRunge.Mopr.Workbench.Core.Localization;

/// <summary>
/// Exposes the current MOPR culture to WPF bindings without owning culture state.
/// </summary>
public sealed class ApplicationLocalizationSource : BindableBase, IDisposable
{
    public const string ResourceKey = "MoprApplicationLocalizationSource";
    private readonly IApplicationCultureService _cultureService;

    public ApplicationLocalizationSource(IApplicationCultureService cultureService)
    {
        _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
        _cultureService.CultureChanged += OnCultureChanged;
    }

    public CultureInfo CurrentCulture => _cultureService.CurrentCulture;
    public XmlLanguage CurrentLanguage => XmlLanguage.GetLanguage(CurrentCulture.IetfLanguageTag);

    public void Dispose() => _cultureService.CultureChanged -= OnCultureChanged;

    private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
    {
        RaisePropertyChanged(nameof(CurrentCulture));
        RaisePropertyChanged(nameof(CurrentLanguage));
    }
}
