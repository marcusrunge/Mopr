using Prism.Mvvm;
using System;
using System.ComponentModel;
using System.Reflection;
using System.Resources;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Core.Localization;

/// <summary>
/// Resolves one strongly typed resource for the culture exposed by the application localization source.
/// </summary>
internal sealed class LocalizedResourceBindingSource : BindableBase, IWeakEventListener
{
    private readonly ApplicationLocalizationSource _localizationSource;
    private readonly string _resourceKey;
    private readonly ResourceManager _resourceManager;

    public LocalizedResourceBindingSource(ApplicationLocalizationSource localizationSource, Type resourceType, string resourceKey)
    {
        _localizationSource = localizationSource ?? throw new ArgumentNullException(nameof(localizationSource));
        ArgumentNullException.ThrowIfNull(resourceType);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceKey);
        _resourceKey = resourceKey;
        _resourceManager = ResolveResourceManager(resourceType);
        PropertyChangedEventManager.AddListener(_localizationSource, this, string.Empty);
    }

    public string Value => _resourceManager.GetString(_resourceKey, _localizationSource.CurrentCulture) ?? $"[[{_resourceKey}]]";

    public bool ReceiveWeakEvent(Type managerType, object sender, EventArgs e)
    {
        if (managerType != typeof(PropertyChangedEventManager)) return false;
        RaisePropertyChanged(nameof(Value));
        return true;
    }

    private static ResourceManager ResolveResourceManager(Type resourceType)
    {
        var property = resourceType.GetProperty("ResourceManager", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        return property?.GetValue(null) as ResourceManager ?? throw new InvalidOperationException($"The resource type '{resourceType.FullName}' does not expose a static ResourceManager property.");
    }
}
