using System.Windows.Input;
using HelixToolkit.Wpf.SharpDX;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Behaviors;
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
}
