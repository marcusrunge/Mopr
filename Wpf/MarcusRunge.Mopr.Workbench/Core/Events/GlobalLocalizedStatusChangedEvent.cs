using Prism.Events;

namespace MarcusRunge.Mopr.Workbench.Core.Events;

/// <summary>
/// Carries a language-neutral resource identity for a currently visible shell status.
/// </summary>
public sealed class GlobalLocalizedStatusChangedEvent : PubSubEvent<string>
{
}
