using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contexts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Implementations;
using Microsoft.EntityFrameworkCore;

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Test;

public sealed class PersistenceOperationTrackingTests
{
    [Fact]
    public async Task TrackedContext_ReleasesLeaseAfterAsyncDisposal()
    {
        var state = new PersistenceOperationState();
        var options = new DbContextOptionsBuilder<PersistenceDbContext>().UseInMemoryDatabase($"Tracking-{Guid.NewGuid():N}").Options;
        var context = new PersistenceDbContext(options);
        context.AttachOperationLease(state.BeginOperation());
        Assert.True(state.IsBusy);

        await context.DisposeAsync();
        Assert.False(state.IsBusy);
        Assert.Equal(0, state.ActiveOperationCount);
    }

    [Fact]
    public void TrackedContexts_RemainBusyUntilAllAreDisposed()
    {
        var state = new PersistenceOperationState();
        var options = new DbContextOptionsBuilder<PersistenceDbContext>().UseInMemoryDatabase($"Tracking-{Guid.NewGuid():N}").Options;
        using var first = new PersistenceDbContext(options);
        using var second = new PersistenceDbContext(options);
        first.AttachOperationLease(state.BeginOperation());
        second.AttachOperationLease(state.BeginOperation());

        first.Dispose();
        Assert.True(state.IsBusy);
        Assert.Equal(1, state.ActiveOperationCount);
        second.Dispose();
        Assert.False(state.IsBusy);
        Assert.Equal(0, state.ActiveOperationCount);
    }

    [Fact]
    public async Task ContextDisposal_AfterFailedDatabaseOperation_ReleasesLease()
    {
        var state = new PersistenceOperationState();
        var options = new DbContextOptionsBuilder<PersistenceDbContext>().UseInMemoryDatabase($"Tracking-{Guid.NewGuid():N}").Options;
        await using (var context = new PersistenceDbContext(options))
        {
            context.AttachOperationLease(state.BeginOperation());
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await Task.Yield();
                throw new InvalidOperationException("Simulated failure");
            });
            Assert.True(state.IsBusy);
        }

        Assert.False(state.IsBusy);
    }
}
