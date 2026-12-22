namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;

/// <summary>
/// Exposes the aggregate activity of the Persistence module without controlling database access.
/// </summary>
public interface IPersistenceOperationState
{
    /// <summary>Occurs when the aggregate operation count changes.</summary>
    event EventHandler<PersistenceOperationStateChangedEventArgs>? StateChanged;

    /// <summary>Gets the number of registered operations that have not completed.</summary>
    int ActiveOperationCount { get; }

    /// <summary>Gets whether at least one registered operation is active.</summary>
    bool IsBusy { get; }
}
