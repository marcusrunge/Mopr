using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Implementations;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Test;

public sealed class PersistenceOperationStateTests
{
    [Fact]
    public void OverlappingOperations_StayBusyUntilLastLeaseEnds()
    {
        var state = new PersistenceOperationState();
        var snapshots = new List<int>();
        state.StateChanged += (_, args) => snapshots.Add(args.ActiveOperationCount);

        using var first = state.BeginOperation();
        using var second = state.BeginOperation();
        Assert.True(state.IsBusy);
        Assert.Equal(2, state.ActiveOperationCount);

        second.Dispose();
        Assert.True(state.IsBusy);
        first.Dispose();
        Assert.False(state.IsBusy);
        Assert.Equal([1, 2, 1, 0], snapshots);
    }

    [Fact]
    public void DoubleDispose_DoesNotReleaseAnotherOperation()
    {
        var state = new PersistenceOperationState();
        using var first = state.BeginOperation();
        using var second = state.BeginOperation();
        first.Dispose();
        first.Dispose();
        Assert.Equal(1, state.ActiveOperationCount);
        Assert.True(state.IsBusy);
        second.Dispose();
        Assert.False(state.IsBusy);
    }

    [Fact]
    public void FailingAndReentrantObservers_DoNotCorruptState()
    {
        var state = new PersistenceOperationState();
        var snapshots = new List<int>();
        state.StateChanged += (_, _) => throw new InvalidOperationException("Observer failure");
        var nestedStarted = false;
        state.StateChanged += (_, args) =>
        {
            snapshots.Add(args.ActiveOperationCount);
            if (args.ActiveOperationCount == 1 && !nestedStarted)
            {
                nestedStarted = true;
                using var nested = state.BeginOperation();
            }
        };

        using (state.BeginOperation()) Assert.True(state.IsBusy);
        Assert.Equal([1, 2, 1, 0], snapshots);
        Assert.False(state.IsBusy);
    }

    [Fact]
    public async Task ParallelOperations_ReleaseExactlyOnce()
    {
        var state = new PersistenceOperationState();
        using var start = new ManualResetEventSlim(false);
        var tasks = Enumerable.Range(0, 32).Select(_ => Task.Run(() =>
        {
            start.Wait(TestContext.Current.CancellationToken);
            using var lease = state.BeginOperation();
            Thread.Yield();
        }, TestContext.Current.CancellationToken)).ToArray();

        start.Set();
        await Task.WhenAll(tasks);
        Assert.Equal(0, state.ActiveOperationCount);
        Assert.False(state.IsBusy);
    }
}
