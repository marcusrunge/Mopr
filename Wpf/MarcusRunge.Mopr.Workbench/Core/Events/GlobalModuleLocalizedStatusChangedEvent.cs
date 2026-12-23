using Prism.Events;
using System.Resources;

namespace MarcusRunge.Mopr.Workbench.Core.Events;

/// <summary>
/// Identifies the resource that supplies a localized global status message.
/// </summary>
public sealed record GlobalModuleLocalizedStatus(ResourceManager ResourceManager, string ResourceKey);

/// <summary>
/// Publishes a language-neutral global status from an application module.
/// </summary>
public sealed class GlobalModuleLocalizedStatusChangedEvent : PubSubEvent<GlobalModuleLocalizedStatus>
{
}
