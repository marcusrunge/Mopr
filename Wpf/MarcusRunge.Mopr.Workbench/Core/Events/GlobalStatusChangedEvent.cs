using Prism.Events;

namespace MarcusRunge.Mopr.Workbench.Core.Events
{
    /// <summary>
    /// Publishes an application-wide status message for the shell status bar.
    /// </summary>
    public sealed class GlobalStatusChangedEvent : PubSubEvent<string>
    {
    }
}