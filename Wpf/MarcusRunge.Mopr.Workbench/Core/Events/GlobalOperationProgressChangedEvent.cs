using Prism.Events;
using System;

namespace MarcusRunge.Mopr.Workbench.Core.Events;

/// <summary>Publishes the progress of a user-visible application operation.</summary>
public sealed class GlobalOperationProgressChangedEvent : PubSubEvent<GlobalOperationProgress>
{
}

/// <summary>Identifies one operation so delayed progress cannot revive a completed operation.</summary>
public sealed record GlobalOperationProgress(Guid OperationId, bool IsActive, int Processed, int Total);
