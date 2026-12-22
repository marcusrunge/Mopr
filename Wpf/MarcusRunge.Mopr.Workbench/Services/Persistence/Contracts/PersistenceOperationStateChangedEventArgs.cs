namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;

/// <summary>Describes a consistent snapshot of aggregate Persistence activity.</summary>
public sealed class PersistenceOperationStateChangedEventArgs(int activeOperationCount) : EventArgs
{
    /// <summary>Gets the number of active operations at the time of the change.</summary>
    public int ActiveOperationCount { get; } = activeOperationCount;

    /// <summary>Gets whether the Persistence module was busy at the time of the change.</summary>
    public bool IsBusy => ActiveOperationCount > 0;
}
