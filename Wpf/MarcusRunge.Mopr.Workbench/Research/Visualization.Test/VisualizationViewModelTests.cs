using MarcusRunge.Mopr.Workbench.Research.Visualization.Properties;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Services;
using MarcusRunge.Mopr.Workbench.Research.Visualization.ViewModels;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Test;

public sealed class VisualizationViewModelTests
{
    private static ReferenceMesh CreateReference(string key, double offset) => new(key, new TriangleMesh(
        [new(offset, 0, 0), new(offset + 1, 0, 0), new(offset, 1, 0)],
        [0, 1, 2],
        [new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)]));

    [Fact]
    public Task CancellationDuringLoadDoesNotPublishPartialGeometry() => DispatcherTest.RunAsync(async () =>
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<ReferenceMesh>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var viewModel = new VisualizationViewModel(async (_, token) =>
        {
            started.TrySetResult(true);
            return await release.Task.WaitAsync(token);
        });

        Task loading = viewModel.LoadAsync();
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        viewModel.CancelLoad();
        await loading.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Null(viewModel.DisplayGeometry);
        Assert.Equal(Resources.Cancelled, viewModel.StatusText);
        Assert.False(viewModel.IsLoading);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task SuccessfulReplacementReplacesOnlyThePublishedReference() => DispatcherTest.RunAsync(async () =>
    {
        int loadNumber = 0;
        using var viewModel = new VisualizationViewModel((key, _) =>
            Task.FromResult(CreateReference(key, Interlocked.Increment(ref loadNumber) == 1 ? 0 : 100)));

        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        var previousGeometry = Assert.IsType<HelixToolkit.SharpDX.MeshGeometry3D>(viewModel.DisplayGeometry);
        viewModel.SelectedModel = viewModel.ModelChoices.Single(choice => choice.Key == ReferenceModelFactory.Cube);
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.NotSame(previousGeometry, viewModel.DisplayGeometry);
        Assert.Equal(3, previousGeometry.Positions!.Count);
        Assert.Equal(Resources.Cube, viewModel.DisplayedModelName);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task LateCancelledLoadCannotReplaceNewerModel() => DispatcherTest.RunAsync(async () =>
    {
        var oldStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldResult = new TaskCompletionSource<ReferenceMesh>(TaskCreationOptions.RunContinuationsAsynchronously);
        var newer = CreateReference(ReferenceModelFactory.Cube, 100);
        using var viewModel = new VisualizationViewModel((key, _) =>
        {
            if (key == ReferenceModelFactory.Sphere)
            {
                oldStarted.TrySetResult(true);
                return oldResult.Task;
            }
            return Task.FromResult(newer);
        });

        Task oldLoad = viewModel.LoadAsync();
        await oldStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        viewModel.SelectedModel = viewModel.ModelChoices.Single(choice => choice.Key == ReferenceModelFactory.Cube);
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        var publishedGeometry = viewModel.DisplayGeometry;
        Assert.NotNull(publishedGeometry);

        oldResult.SetResult(CreateReference(ReferenceModelFactory.Sphere, -100));
        await oldLoad.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Same(publishedGeometry, viewModel.DisplayGeometry);
        Assert.Equal(Resources.Cube, viewModel.DisplayedModelName);
        Assert.Equal(Resources.Ready, viewModel.StatusText);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task ShutdownCancelsInFlightLoadAndPreventsPublication() => DispatcherTest.RunAsync(async () =>
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<ReferenceMesh>(TaskCreationOptions.RunContinuationsAsynchronously);
        var viewModel = new VisualizationViewModel(async (_, token) =>
        {
            started.TrySetResult(true);
            return await release.Task.WaitAsync(token);
        });

        Task loading = viewModel.LoadAsync();
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        viewModel.BeginShutdown();
        await loading.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Null(viewModel.DisplayGeometry);
        Assert.False(viewModel.IsLoading);
        Assert.False(viewModel.LoadCommand.CanExecute(null));
        viewModel.Dispose();
    }, TestContext.Current.CancellationToken);
}

