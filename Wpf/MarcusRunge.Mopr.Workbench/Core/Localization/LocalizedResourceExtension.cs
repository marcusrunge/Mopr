using System;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using System.Globalization;
using System.Reflection;
using System.Resources;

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
        var application = Application.Current;
        if (application is null) return ResolveStaticResource(ResourceType, Key);
        var localizationSource = application.Resources[ApplicationLocalizationSource.ResourceKey] as ApplicationLocalizationSource ?? throw new InvalidOperationException("The MOPR application localization source has not been registered.");
        var source = new LocalizedResourceBindingSource(localizationSource, ResourceType, Key);
        return new Binding(nameof(LocalizedResourceBindingSource.Value)) { Mode = BindingMode.OneWay, Source = source }.ProvideValue(serviceProvider);
    }

    private static string ResolveStaticResource(Type resourceType, string resourceKey)
    {
        // Isolated WPF controls and design-time views may be constructed without an Application.
        // Only this context uses a static value; the running application keeps its dynamic binding.
        var property = resourceType.GetProperty("ResourceManager", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        var resourceManager = property?.GetValue(null) as ResourceManager ?? throw new InvalidOperationException($"The resource type '{resourceType.FullName}' does not expose a static ResourceManager property.");
        return resourceManager.GetString(resourceKey, CultureInfo.CurrentUICulture) ?? $"[[{resourceKey}]]";
    }
}
