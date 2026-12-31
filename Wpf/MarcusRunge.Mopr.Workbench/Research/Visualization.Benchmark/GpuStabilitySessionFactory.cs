using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using HelixToolkit.SharpDX;
using HelixToolkit.Wpf.SharpDX;
using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;

internal static class GpuStabilitySessionFactory
{
    public static async ValueTask<BenchmarkSession> CreateAsync(Window window, GpuMeshScenario scenario,
        GpuBenchmarkOptions options, CancellationToken cancellationToken)
    {
        GpuPreparedMesh prepared = await GpuMeshFactory.CreateAsync(scenario, cancellationToken).ConfigureAwait(false);
        var dispatcher = window.Dispatcher;
        var setup = await dispatcher.InvokeAsync(() =>
        {
            var effectsManager = new DefaultEffectsManager();
            var viewport = new Viewport3DX
            {
                EffectsManager = effectsManager,
                Width = options.RenderingWidth,
                Height = options.RenderingHeight
            };
            viewport.Items.Add(new DirectionalLight3D { Color = System.Windows.Media.Colors.White, Direction = new(-0.7, -0.6, -1) });
            var firstRender = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler rendered = (_, _) =>
            {
                if (viewport.RenderHost is { } host &&
                    Convert.ToInt32(host.ActualWidth, CultureInfo.InvariantCulture) == options.RenderingWidth &&
                    Convert.ToInt32(host.ActualHeight, CultureInfo.InvariantCulture) == options.RenderingHeight)
                    firstRender.TrySetResult(System.Diagnostics.Stopwatch.GetTimestamp());
            };
            EventHandler<HelixToolkit.SharpDX.Utilities.RelayExceptionEventArgs> renderException = (_, args) => firstRender.TrySetException(args.Exception);
            EventHandler closed = (_, _) => firstRender.TrySetException(new InvalidOperationException("GPU stability window closed during the cycle."));
            viewport.OnRendered += rendered;
            viewport.RenderExceptionOccurred += renderException;
            window.Closed += closed;
            long rendererStartTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            window.Content = viewport;
            window.UpdateLayout();
            viewport.UpdateLayout();
            return new GpuStabilityViewportSetup(viewport, effectsManager, firstRender, rendererStartTimestamp,
                rendered, renderException, closed);
        }, DispatcherPriority.Normal, cancellationToken);

        bool effectsManagerDisposeAttempted = false;
        try
        {
            var initialTelemetry = await NvidiaSmiTelemetry.CaptureAsync("before-renderer-initialization", cancellationToken).ConfigureAwait(false);
            BenchmarkSession inner = await GpuViewportBenchmarkSession.CreateAsync(window, setup.Viewport, setup.EffectsManager,
                prepared, options with { WarmupSeconds = 0 }, initialTelemetry, setup.FirstRender.Task,
                setup.RendererStartTimestamp, () => effectsManagerDisposeAttempted = true, cancellationToken).ConfigureAwait(false);
            return new BenchmarkSession(inner.ExecuteAsync, async () =>
            {
                try { await inner.DisposeAsync().ConfigureAwait(false); }
                finally
                {
                    await dispatcher.InvokeAsync(() =>
                    {
                        setup.Viewport.OnRendered -= setup.RenderedHandler;
                        setup.Viewport.RenderExceptionOccurred -= setup.RenderExceptionHandler;
                        window.Closed -= setup.WindowClosedHandler;
                        if (ReferenceEquals(window.Content, setup.Viewport)) window.Content = null;
                    }, DispatcherPriority.Send).Task.ConfigureAwait(false);
                }
            }, inner.ValidateOutputAsync, () => inner.GpuMetadata);
        }
        catch
        {
            await dispatcher.InvokeAsync(() =>
            {
                setup.Viewport.OnRendered -= setup.RenderedHandler;
                setup.Viewport.RenderExceptionOccurred -= setup.RenderExceptionHandler;
                window.Closed -= setup.WindowClosedHandler;
                if (ReferenceEquals(window.Content, setup.Viewport)) window.Content = null;
                if (!effectsManagerDisposeAttempted) setup.EffectsManager.Dispose();
            }, DispatcherPriority.Send);
            throw;
        }
    }

    private sealed record GpuStabilityViewportSetup(
        Viewport3DX Viewport,
        DefaultEffectsManager EffectsManager,
        TaskCompletionSource<long> FirstRender,
        long RendererStartTimestamp,
        EventHandler RenderedHandler,
        EventHandler<HelixToolkit.SharpDX.Utilities.RelayExceptionEventArgs> RenderExceptionHandler,
        EventHandler WindowClosedHandler);
}
