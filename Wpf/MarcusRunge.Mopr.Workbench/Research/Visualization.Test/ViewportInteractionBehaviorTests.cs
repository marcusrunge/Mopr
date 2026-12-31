using System.Windows.Input;
using HelixToolkit.SharpDX.Utilities;
using HelixToolkit.Wpf.SharpDX;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Behaviors;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Properties;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Services;
using MarcusRunge.Mopr.Workbench.Research.Visualization.ViewModels;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Test;

public sealed class ViewportInteractionBehaviorTests
{
    [Fact]
    public Task ReplacesHelixMouseBindingsWithOrbitAndMiddleButtonPan() => DispatcherTest.RunAsync(() =>
    {
        var viewport = new Viewport3DX();
        int originalBindingCount = viewport.InputBindings.Count;
        ViewportInteractionBehavior.SetEnabled(viewport, true);

        Assert.Equal(2, viewport.InputBindings.Count);
        Assert.Contains(viewport.InputBindings.Cast<MouseBinding>(), binding =>
            binding.Command == ViewportCommands.Rotate && binding.MouseAction == MouseAction.LeftClick);
        Assert.Contains(viewport.InputBindings.Cast<MouseBinding>(), binding =>
            binding.Command == ViewportCommands.Pan && binding.MouseAction == MouseAction.MiddleClick);

        ViewportInteractionBehavior.SetEnabled(viewport, false);
        Assert.Equal(originalBindingCount, viewport.InputBindings.Count);
        return Task.CompletedTask;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task RenderExceptionIsReportedWithoutDiscardingCurrentGeometry() => DispatcherTest.RunAsync(async () =>
    {
        using var viewModel = new VisualizationViewModel((key, _) => Task.FromResult(new ReferenceMesh(key, new TriangleMesh(
            [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)], [0, 1, 2],
            [new(0, 0, 1), new(0, 0, 1), new(0, 0, 1)]))));
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);
        var geometry = viewModel.DisplayGeometry;
        var viewport = new Viewport3DX { DataContext = viewModel };
        ViewportBehavior.SetTrackViewport(viewport, true);
        var args = new RelayExceptionEventArgs(new InvalidOperationException("device-lost"));

        ViewportBehavior.HandleRenderException(viewport, args);

        Assert.True(args.Handled);
        Assert.Same(geometry, viewModel.DisplayGeometry);
        Assert.Equal(Resources.RenderingFailureMessage, viewModel.ErrorMessage);
        Assert.Contains("device-lost", viewModel.TechnicalErrorDetails);
        ViewportBehavior.SetTrackViewport(viewport, false);
    }, TestContext.Current.CancellationToken);
}
