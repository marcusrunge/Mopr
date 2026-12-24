using MarcusRunge.Mopr.Workbench.Core.Events;
using Prism.Events;
using System;
using System.Collections.Generic;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test.ViewModels;

/// <summary>
/// Verifies the operation identity and delivery contract used by the global progress display.
/// </summary>
public sealed class GlobalOperationProgressEventTests
{
    [Fact]
    public void Publish_StartUpdateAndCompletion_PreservesOperationIdentityAndOrder()
    {
        var eventAggregator = new EventAggregator();
        var received = new List<GlobalOperationProgress>();
        Guid operationId = Guid.NewGuid();
        var progressEvent = eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>();
        SubscriptionToken subscription = progressEvent.Subscribe(received.Add, ThreadOption.PublisherThread);

        progressEvent.Publish(new GlobalOperationProgress(operationId, true, 0, 0));
        progressEvent.Publish(new GlobalOperationProgress(operationId, true, 4, 10));
        progressEvent.Publish(new GlobalOperationProgress(operationId, false, 0, 0));

        Assert.Collection(received,
            start => { Assert.Equal(operationId, start.OperationId); Assert.True(start.IsActive); Assert.Equal(0, start.Total); },
            update => { Assert.Equal(operationId, update.OperationId); Assert.True(update.IsActive); Assert.Equal(4, update.Processed); Assert.Equal(10, update.Total); },
            completion => { Assert.Equal(operationId, completion.OperationId); Assert.False(completion.IsActive); });

        progressEvent.Unsubscribe(subscription);
    }

    [Fact]
    public void Publish_DistinctOperations_KeepTheirOwnIdentifiers()
    {
        var eventAggregator = new EventAggregator();
        var received = new List<GlobalOperationProgress>();
        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();
        var progressEvent = eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>();
        SubscriptionToken subscription = progressEvent.Subscribe(received.Add, ThreadOption.PublisherThread);

        progressEvent.Publish(new GlobalOperationProgress(firstId, true, 1, 5));
        progressEvent.Publish(new GlobalOperationProgress(secondId, true, 0, 0));
        progressEvent.Publish(new GlobalOperationProgress(firstId, false, 0, 0));

        Assert.Equal([firstId, secondId, firstId], received.ConvertAll(value => value.OperationId));
        Assert.True(received[1].IsActive);
        Assert.False(received[2].IsActive);

        progressEvent.Unsubscribe(subscription);
    }

    [Fact]
    public void Unsubscribe_PreventsFurtherProgressNotifications()
    {
        var eventAggregator = new EventAggregator();
        var received = new List<GlobalOperationProgress>();
        var progressEvent = eventAggregator.GetEvent<GlobalOperationProgressChangedEvent>();
        SubscriptionToken subscription = progressEvent.Subscribe(received.Add, ThreadOption.PublisherThread);

        progressEvent.Publish(new GlobalOperationProgress(Guid.NewGuid(), true, 0, 0));
        progressEvent.Unsubscribe(subscription);
        progressEvent.Publish(new GlobalOperationProgress(Guid.NewGuid(), false, 0, 0));

        Assert.Single(received);
    }
}
