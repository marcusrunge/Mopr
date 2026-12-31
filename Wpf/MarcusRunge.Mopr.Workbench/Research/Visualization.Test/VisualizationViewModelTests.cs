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
    public Task NavigationCommandsRequireModelAndNeverModifyPublishedGeometry() => DispatcherTest.RunAsync(async () =>
    {
        using var viewModel = new VisualizationViewModel((key, _) => Task.FromResult(CreateReference(key, 120)));
        var commands = new[]
        {
            viewModel.FitToModelCommand, viewModel.ResetViewCommand, viewModel.FitShortcutCommand,
            viewModel.ResetShortcutCommand, viewModel.AnteriorViewCommand, viewModel.PosteriorViewCommand,
            viewModel.LeftViewCommand, viewModel.RightViewCommand, viewModel.SuperiorViewCommand, viewModel.InferiorViewCommand
        };
        Assert.All(commands, command => Assert.False(command.CanExecute(null)));

        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        var geometry = Assert.IsType<HelixToolkit.SharpDX.MeshGeometry3D>(viewModel.DisplayGeometry);
        var positions = geometry.Positions!.ToArray();
        var indices = geometry.TriangleIndices!.ToArray();
        Assert.Equal(new System.Windows.Media.Media3D.Point3D(0, 0, 0), viewModel.CameraTarget);
        Assert.True(viewModel.ZoomDistanceLimitNear > 0);
        Assert.True(viewModel.ZoomDistanceLimitFar > viewModel.ZoomDistanceLimitNear);
        Assert.All(commands, command => Assert.True(command.CanExecute(null)));

        foreach (var command in commands) command.Execute(null);

        Assert.Same(geometry, viewModel.DisplayGeometry);
        Assert.Equal(positions, geometry.Positions!.ToArray());
        Assert.Equal(indices, geometry.TriangleIndices!.ToArray());
    }, TestContext.Current.CancellationToken);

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
        viewModel.CancelLoad();
        Assert.Equal(Resources.Ready, viewModel.StatusText);
        viewModel.SelectedModel = viewModel.ModelChoices.Single(choice => choice.Key == ReferenceModelFactory.Cube);
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.NotSame(previousGeometry, viewModel.DisplayGeometry);
        Assert.Equal(3, previousGeometry.Positions!.Count);
        Assert.Equal(Resources.Cube, viewModel.DisplayedModelName);
        for (int i = 0; i < 5; i++)
        {
            var previous = viewModel.DisplayGeometry;
            viewModel.SelectedModel = viewModel.ModelChoices[i % viewModel.ModelChoices.Count];
            await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
            Assert.NotSame(previous, viewModel.DisplayGeometry);
            Assert.NotNull(viewModel.DisplayGeometry);
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task FailedReplacementPreservesLastSceneAndAllowsRecovery() => DispatcherTest.RunAsync(async () =>
    {
        bool failNextRequest = false;
        using var viewModel = new VisualizationViewModel((key, _) =>
        {
            if (failNextRequest) throw new InvalidOperationException("render-budget-sentinel");
            return Task.FromResult(CreateReference(key, key == ReferenceModelFactory.Cube ? 100 : 0));
        });

        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        var previousGeometry = Assert.IsType<HelixToolkit.SharpDX.MeshGeometry3D>(viewModel.DisplayGeometry);
        string previousName = viewModel.DisplayedModelName;
        viewModel.SelectedModel = viewModel.ModelChoices.Single(choice => choice.Key == ReferenceModelFactory.Cube);
        failNextRequest = true;
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.Same(previousGeometry, viewModel.DisplayGeometry);
        Assert.Equal(previousName, viewModel.DisplayedModelName);
        Assert.Equal(Resources.LoadFailureMessage, viewModel.ErrorMessage);
        Assert.Contains("render-budget-sentinel", viewModel.TechnicalErrorDetails);

        failNextRequest = false;
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.NotSame(previousGeometry, viewModel.DisplayGeometry);
        Assert.Equal(Resources.Cube, viewModel.DisplayedModelName);
        Assert.Empty(viewModel.TechnicalErrorDetails);
        Assert.Equal(Resources.Ready, viewModel.StatusText);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task RenderingPrecisionRejectionPreservesSceneAndAllowsRecovery() => DispatcherTest.RunAsync(async () =>
    {
        bool returnLowPrecisionMesh = false;
        using var viewModel = new VisualizationViewModel((key, _) =>
        {
            var mesh = returnLowPrecisionMesh
                ? new TriangleMesh([new(0, 0, 0), new(123456.789, 0, 0), new(0, 98765.4321, 0)],
                    [0, 1, 2], [new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)])
                : CreateReference(key, 0).Mesh;
            return Task.FromResult(new ReferenceMesh(key, mesh));
        });
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        var previousGeometry = viewModel.DisplayGeometry;
        string previousName = viewModel.DisplayedModelName;
        viewModel.SelectedModel = viewModel.ModelChoices.Single(choice => choice.Key == ReferenceModelFactory.Cube);
        returnLowPrecisionMesh = true;

        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.Same(previousGeometry, viewModel.DisplayGeometry);
        Assert.Equal(previousName, viewModel.DisplayedModelName);
        Assert.Equal(Resources.LoadFailureMessage, viewModel.ErrorMessage);
        Assert.Contains("configured tolerance", viewModel.TechnicalErrorDetails);

        returnLowPrecisionMesh = false;
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        Assert.NotSame(previousGeometry, viewModel.DisplayGeometry);
        Assert.Equal(Resources.Ready, viewModel.StatusText);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task InvalidReplacementCameraPosePreservesPublishedScene() => DispatcherTest.RunAsync(async () =>
    {
        using var viewModel = new VisualizationViewModel((key, _) => Task.FromResult(CreateReference(key, 50)));
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        var previousGeometry = viewModel.DisplayGeometry;
        string previousName = viewModel.DisplayedModelName;
        viewModel.SelectedModel = viewModel.ModelChoices.Single(choice => choice.Key == ReferenceModelFactory.Cylinder);
        viewModel.Camera.FieldOfView = 180;

        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.Same(previousGeometry, viewModel.DisplayGeometry);
        Assert.Equal(previousName, viewModel.DisplayedModelName);
        Assert.Equal(Resources.LoadFailureMessage, viewModel.ErrorMessage);
        Assert.Contains("fieldOfView", viewModel.TechnicalErrorDetails);

        viewModel.Camera.FieldOfView = 45;
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        Assert.NotSame(previousGeometry, viewModel.DisplayGeometry);
        Assert.Equal(Resources.Ready, viewModel.StatusText);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task CancelledLoadCanBeFollowedByIndependentSuccessfulRequest() => DispatcherTest.RunAsync(async () =>
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int requestCount = 0;
        using var viewModel = new VisualizationViewModel(async (key, token) =>
        {
            if (Interlocked.Increment(ref requestCount) == 1)
            {
                started.TrySetResult(true);
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            return CreateReference(key, 0);
        });

        Task cancelledRequest = viewModel.LoadAsync();
        await started.Task.WaitAsync(TestContext.Current.CancellationToken);
        viewModel.CancelLoad();
        await cancelledRequest.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Null(viewModel.DisplayGeometry);

        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(viewModel.DisplayGeometry);
        Assert.Equal(Resources.Ready, viewModel.StatusText);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task ResizeAndRapidCameraViewsRemainFiniteAcrossReplacement() => DispatcherTest.RunAsync(async () =>
    {
        using var viewModel = new VisualizationViewModel((key, _) => Task.FromResult(CreateReference(key, 200)));
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        var geometry = Assert.IsType<HelixToolkit.SharpDX.MeshGeometry3D>(viewModel.DisplayGeometry);
        var positions = geometry.Positions!.ToArray();
        viewModel.ViewportAspectRatio = 0.62;

        for (int i = 0; i < 3; i++)
        {
            viewModel.AnteriorViewCommand.Execute(null);
            viewModel.SuperiorViewCommand.Execute(null);
            viewModel.InferiorViewCommand.Execute(null);
            viewModel.FitToModelCommand.Execute(null);
            viewModel.ResetViewCommand.Execute(null);
        }

        Assert.All(new[] { viewModel.Camera.Position.X, viewModel.Camera.Position.Y, viewModel.Camera.Position.Z,
            viewModel.Camera.LookDirection.X, viewModel.Camera.LookDirection.Y, viewModel.Camera.LookDirection.Z,
            viewModel.Camera.UpDirection.X, viewModel.Camera.UpDirection.Y, viewModel.Camera.UpDirection.Z },
            coordinate => Assert.True(double.IsFinite(coordinate)));
        Assert.Equal(positions, geometry.Positions!.ToArray());

        viewModel.SelectedModel = viewModel.ModelChoices.Single(choice => choice.Key == ReferenceModelFactory.Asymmetric);
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        Assert.NotSame(geometry, viewModel.DisplayGeometry);
        Assert.Equal(Resources.AsymmetricCylinder, viewModel.DisplayedModelName);
        Assert.True(double.IsFinite(viewModel.Camera.NearPlaneDistance));
        Assert.True(viewModel.Camera.FarPlaneDistance > viewModel.Camera.NearPlaneDistance);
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
    public Task ShutdownDuringCameraTransitionStopsFurtherNavigation() => DispatcherTest.RunAsync(async () =>
    {
        var viewModel = new VisualizationViewModel((key, _) => Task.FromResult(CreateReference(key, 0)));
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        viewModel.ResetViewCommand.Execute(null);
        Assert.True(viewModel.ResetViewCommand.CanExecute(null));

        viewModel.BeginShutdown();

        Assert.Null(viewModel.DisplayGeometry);
        Assert.False(viewModel.FitToModelCommand.CanExecute(null));
        Assert.False(viewModel.ResetViewCommand.CanExecute(null));
        Assert.False(viewModel.AnteriorViewCommand.CanExecute(null));
        viewModel.Dispose();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task EmptyMeshDoesNotEnableCameraNavigation() => DispatcherTest.RunAsync(async () =>
    {
        using var viewModel = new VisualizationViewModel((key, _) => Task.FromResult(new ReferenceMesh(key, new TriangleMesh([], [], []))));
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(viewModel.DisplayGeometry);
        Assert.False(viewModel.FitToModelCommand.CanExecute(null));
        Assert.False(viewModel.ResetViewCommand.CanExecute(null));
        Assert.False(viewModel.SuperiorViewCommand.CanExecute(null));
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

