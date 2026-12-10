using System;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace MarcusRunge.Mopr.Workbench.Core.Localization;

/// <summary>
/// Creates a dynamic WPF binding for one strongly typed MOPR resource.
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class LocalizedResourceExtension : MarkupExtension
{
    public string Key { get; set; } = string.Empty;
    public Type? ResourceType { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (ResourceType is null) throw new InvalidOperationException("ResourceType must be specified.");
        ArgumentException.ThrowIfNullOrWhiteSpace(Key);
        var application = Application.Current ?? throw new InvalidOperationException("A WPF application is required for dynamic MOPR localization.");
        var localizationSource = application.Resources[ApplicationLocalizationSource.ResourceKey] as ApplicationLocalizationSource ?? throw new InvalidOperationException("The MOPR application localization source has not been registered.");
        var source = new LocalizedResourceBindingSource(localizationSource, ResourceType, Key);
        return new Binding(nameof(LocalizedResourceBindingSource.Value)) { Mode = BindingMode.OneWay, Source = source }.ProvideValue(serviceProvider);
    }
}
