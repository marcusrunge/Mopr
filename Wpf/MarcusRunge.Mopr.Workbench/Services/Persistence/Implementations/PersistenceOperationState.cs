using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Implementations;

/// <summary>Tracks overlapping Persistence operations and serializes state notifications.</summary>
internal sealed class PersistenceOperationState : IPersistenceOperationState
{
    private readonly object _synchronization = new();
    private readonly Queue<PersistenceOperationStateChangedEventArgs> _pendingNotifications = new();
    private int _activeOperationCount;
    private bool _publishing;

    public event EventHandler<PersistenceOperationStateChangedEventArgs>? StateChanged;

    public int ActiveOperationCount
    {
        get { lock (_synchronization) return _activeOperationCount; }
    }

    public bool IsBusy
    {
        get { lock (_synchronization) return _activeOperationCount > 0; }
    }

    /// <summary>Registers one operation until its lease is disposed.</summary>
    internal IDisposable BeginOperation()
    {
        lock (_synchronization)
        {
            if (_activeOperationCount == int.MaxValue) throw new InvalidOperationException("The Persistence operation count has reached its limit.");
            EnqueueChange(++_activeOperationCount);
        }

        PublishPending();
        return new OperationLease(this);
    }

    private void CompleteOperation()
    {
        lock (_synchronization)
        {
            if (_activeOperationCount == 0) throw new InvalidOperationException("No Persistence operation is active.");
            EnqueueChange(--_activeOperationCount);
        }

        PublishPending();
    }

    private void EnqueueChange(int count) => _pendingNotifications.Enqueue(new PersistenceOperationStateChangedEventArgs(count));

    private void PublishPending()
    {
        lock (_synchronization)
        {
            if (_publishing) return;
            _publishing = true;
        }

        while (true)
        {
            PersistenceOperationStateChangedEventArgs next;
            EventHandler<PersistenceOperationStateChangedEventArgs>? handlers;
            lock (_synchronization)
            {
                if (_pendingNotifications.Count == 0)
                {
                    _publishing = false;
                    return;
                }

                next = _pendingNotifications.Dequeue();
                handlers = StateChanged;
            }

            // A failing observer must not affect database work or suppress later notifications.
            if (handlers is null) continue;
            foreach (EventHandler<PersistenceOperationStateChangedEventArgs> handler in handlers.GetInvocationList())
            {
                try { handler(this, next); }
                catch (Exception) { /* Observers are isolated from Persistence operations. */ }
            }
        }
    }

    private sealed class OperationLease(PersistenceOperationState owner) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            owner.CompleteOperation();
        }
    }
}
