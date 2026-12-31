using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using HelixToolkit.SharpDX;
using HelixToolkit.Wpf.SharpDX;
using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using SharpDX;
using WpfPoint3D = System.Windows.Media.Media3D.Point3D;
using WpfVector3D = System.Windows.Media.Media3D.Vector3D;
using ResearchVector3D = MarcusRunge.Mopr.Workbench.Research.Volume.Vector3D;
using PerspectiveCamera = HelixToolkit.Wpf.SharpDX.PerspectiveCamera;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;

internal sealed class GpuViewportBenchmarkSession : IAsyncDisposable
{
    private const string FirstFrameObservation = "Viewport3DX.OnRendered callback after geometry submission; render-host callback, not physical display presentation or GPU completion.";
    private const string FrameTimeObservation = "Intervals between HelixToolkit Viewport3DX.OnRendered callbacks; CPU-observed completed render callbacks, not GPU execution or presented frames.";
    private const string FrameRateLimiting = "HelixToolkit/default driver present and VSync behavior not overridden by this harness; inspect driver/system settings before comparisons.";
    private static readonly JsonSerializerOptions ExtensionJsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly Window window;
    private readonly Viewport3DX viewport;
    private readonly DefaultEffectsManager effectsManager;
    private readonly GpuBenchmarkOptions options;
    private readonly GpuPreparedMesh preparedMesh;
    private readonly Dispatcher dispatcher;
    private readonly List<GpuTelemetrySample> lifecycleSamples;
    private readonly List<string> cleanupFailures = [];
    private readonly Task<long> rendererFirstCallback;
    private readonly long rendererInitializationStartTimestamp;
    private readonly Action effectsManagerDisposalAttempted;
    private TaskCompletionSource<long>? firstGeometryRender;
    private ConcurrentQueue<long>? activeFrameCallbacks;
    private TaskCompletionSource<Exception>? activeRenderFailure;
    private readonly EventHandler renderedHandler;
    private readonly EventHandler compositionRenderingHandler;
    private readonly EventHandler windowClosedHandler;
    private readonly EventHandler<HelixToolkit.SharpDX.Utilities.RelayExceptionEventArgs> renderExceptionHandler;
    private MeshGeometryModel3D? model;
    private PerspectiveCamera? camera;
    private CameraState initialCameraState;
    private double modelRadius;
    private int invocationCount;
    private long initializationStartTimestamp;
    private long geometrySubmissionTimestamp;
    private double rendererInitializationMilliseconds;
    private double geometrySubmissionMilliseconds;
    private double modelCreationMilliseconds;
    private int actualWidth;
    private int actualHeight;
    private long activeFrameStartTimestamp;
    private long trajectoryStartTimestamp;
    private GpuAdapterMetadata? adapterMetadata;
    private bool cleanupStarted;
    private bool cleanupSucceeded;
    private GpuBenchmarkRunMetadata? finalMetadata;

    private GpuViewportBenchmarkSession(Window window, Viewport3DX viewport, DefaultEffectsManager effectsManager,
        GpuPreparedMesh preparedMesh, GpuBenchmarkOptions options, IReadOnlyList<GpuTelemetrySample> initialSamples,
        Task<long> rendererFirstCallback, long rendererInitializationStartTimestamp, Action effectsManagerDisposalAttempted)
    {
        this.window = window;
        this.viewport = viewport;
        this.effectsManager = effectsManager;
        this.preparedMesh = preparedMesh;
        this.options = options;
        dispatcher = viewport.Dispatcher;
        lifecycleSamples = [.. initialSamples];
        this.rendererFirstCallback = rendererFirstCallback;
        this.rendererInitializationStartTimestamp = rendererInitializationStartTimestamp;
        this.effectsManagerDisposalAttempted = effectsManagerDisposalAttempted;
        renderedHandler = OnRendered;
        compositionRenderingHandler = UpdateCameraTrajectory;
        windowClosedHandler = OnWindowClosed;
        renderExceptionHandler = OnRenderException;
    }

    public static Task<BenchmarkSession> CreateAsync(Window window, Viewport3DX viewport, DefaultEffectsManager effectsManager,
        GpuPreparedMesh preparedMesh, GpuBenchmarkOptions options, IReadOnlyList<GpuTelemetrySample> initialSamples,
        Task<long> rendererFirstCallback, long rendererInitializationStartTimestamp, Action effectsManagerDisposalAttempted,
        CancellationToken cancellationToken)
    {
        if (viewport.Dispatcher.CheckAccess())
            return CreateOnDispatcherAsync(window, viewport, effectsManager, preparedMesh, options, initialSamples, rendererFirstCallback, rendererInitializationStartTimestamp, effectsManagerDisposalAttempted, cancellationToken);
        return viewport.Dispatcher.InvokeAsync(
            () => CreateOnDispatcherAsync(window, viewport, effectsManager, preparedMesh, options, initialSamples, rendererFirstCallback, rendererInitializationStartTimestamp, effectsManagerDisposalAttempted, cancellationToken),
            DispatcherPriority.Normal, cancellationToken).Task.Unwrap();
    }

    public JsonElement? GetFinalMetadata() => finalMetadata is null ? null : JsonSerializer.SerializeToElement(finalMetadata, ExtensionJsonOptions);

    private static async Task<BenchmarkSession> CreateOnDispatcherAsync(Window window, Viewport3DX viewport, DefaultEffectsManager effectsManager,
        GpuPreparedMesh preparedMesh, GpuBenchmarkOptions options, IReadOnlyList<GpuTelemetrySample> initialSamples,
        Task<long> rendererFirstCallback, long rendererInitializationStartTimestamp, Action effectsManagerDisposalAttempted,
        CancellationToken cancellationToken)
    {
        var session = new GpuViewportBenchmarkSession(window, viewport, effectsManager, preparedMesh, options, initialSamples,
            rendererFirstCallback, rendererInitializationStartTimestamp, effectsManagerDisposalAttempted);
        try
        {
            await session.InitializeRendererAsync(cancellationToken);
            await session.SubmitGeometryAsync(cancellationToken);
            return new BenchmarkSession(session.ExecuteAsync, session.CleanupAsync, session.ValidateOutputAsync, session.GetFinalMetadata);
        }
        catch (Exception initializationException)
        {
            try
            {
                await session.CleanupAsync();
            }
            catch (Exception cleanupException)
            {
                throw new AggregateException("GPU renderer initialization failed and cleanup also reported an error.", initializationException, cleanupException);
            }
            throw;
        }
    }

    private async Task InitializeRendererAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!dispatcher.CheckAccess()) throw new InvalidOperationException("Viewport initialization must run on its owning WPF dispatcher.");
        var dpi = VisualTreeHelper.GetDpi(viewport);
        viewport.Width = options.RenderingWidth / dpi.DpiScaleX;
        viewport.Height = options.RenderingHeight / dpi.DpiScaleY;
        window.Width = viewport.Width;
        window.Height = viewport.Height;
        window.UpdateLayout();
        viewport.UpdateLayout();

        viewport.OnRendered += renderedHandler;
        viewport.RenderExceptionOccurred += renderExceptionHandler;
        window.Closed += windowClosedHandler;
        initializationStartTimestamp = rendererInitializationStartTimestamp;
        long callbackTimestamp = await rendererFirstCallback.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        rendererInitializationMilliseconds = Stopwatch.GetElapsedTime(initializationStartTimestamp, callbackTimestamp).TotalMilliseconds;

        var host = viewport.RenderHost ?? throw new InvalidOperationException("HelixToolkit did not create a render host.");
        if (host.Device is null) throw new InvalidOperationException("HelixToolkit render host has no initialized Direct3D device.");
        using var dxgiDevice = host.Device.QueryInterface<SharpDX.DXGI.Device>();
        using var activeAdapter = dxgiDevice.Adapter;
        var description = activeAdapter.Description;
        actualWidth = Convert.ToInt32(host.ActualWidth, System.Globalization.CultureInfo.InvariantCulture);
        actualHeight = Convert.ToInt32(host.ActualHeight, System.Globalization.CultureInfo.InvariantCulture);
        if (actualWidth != options.RenderingWidth || actualHeight != options.RenderingHeight)
            throw new InvalidOperationException($"Requested render target {options.RenderingWidth}x{options.RenderingHeight}, but HelixToolkit reports {actualWidth}x{actualHeight}.");

        string adapterName = description.Description?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(adapterName)) throw new InvalidOperationException("DirectX returned no active adapter name.");
        bool? preferredMatch = GpuAdapterMatcher.Matches(options.PreferredAdapter, adapterName);
        if (preferredMatch == false)
            throw new InvalidOperationException($"The active DirectX adapter '{adapterName}' does not match the configured preferred adapter '{options.PreferredAdapter}'.");
        var driverVersions = lifecycleSamples.Where(sample => string.Equals(sample.AdapterName, adapterName, StringComparison.OrdinalIgnoreCase))
            .Select(sample => sample.DriverVersion).Where(version => version is not null).Distinct(StringComparer.Ordinal).ToArray();
        string? driverVersion = driverVersions.Length == 1 ? driverVersions[0] : null;
        adapterMetadata = new(adapterName,
            $"vendor-{description.VendorId:x4}:device-{description.DeviceId:x4}:luid-{description.Luid}",
            description.DedicatedVideoMemory, description.SharedSystemMemory, driverVersion,
            host.FeatureLevel.ToString(), "Direct3D 11 / HelixToolkit.Wpf.SharpDX 3.1.2",
            true, options.PreferredAdapter, preferredMatch);
        lifecycleSamples.AddRange(await NvidiaSmiTelemetry.CaptureAsync("after-renderer-initialization", cancellationToken));

        double aspect = (double)actualWidth / actualHeight;
        var fit = CameraNavigationCalculator.CreateFit(preparedMesh.RenderingData.BoundsMinimum, preparedMesh.RenderingData.BoundsMaximum,
            preparedMesh.RenderingData.RenderingOrigin, aspect, 45, new(0, -1, 0), CameraNavigationCalculator.WorldUp);
        initialCameraState = new(fit.Position, fit.Target, fit.UpDirection, fit.NearPlaneDistance, fit.FarPlaneDistance, 45, aspect);
        modelRadius = CameraNavigationCalculator.GetModelRadius(preparedMesh.RenderingData.BoundsMinimum, preparedMesh.RenderingData.BoundsMaximum);
        camera = new PerspectiveCamera();
        ApplyCameraState(initialCameraState);
        viewport.Camera = camera;
    }

    private async Task SubmitGeometryAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!dispatcher.CheckAccess()) throw new InvalidOperationException("Rendering model creation and submission must run on the WPF dispatcher.");
        var createTimer = Stopwatch.StartNew();
        model = new MeshGeometryModel3D
        {
            Geometry = preparedMesh.Geometry,
            Material = new PhongMaterial
            {
                DiffuseColor = new(0.36f, 0.62f, 0.82f, 1f),
                AmbientColor = new(0.12f, 0.14f, 0.17f, 1f),
                SpecularColor = new(0.45f, 0.45f, 0.45f, 1f),
                SpecularShininess = 28
            },
            CullMode = SharpDX.Direct3D11.CullMode.Back,
            FrontCounterClockwise = false
        };
        createTimer.Stop();
        modelCreationMilliseconds = createTimer.Elapsed.TotalMilliseconds;

        var firstFrame = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref firstGeometryRender, firstFrame);
        geometrySubmissionTimestamp = Stopwatch.GetTimestamp();
        viewport.Items.Add(model);
        viewport.RenderHost?.InvalidateRender();
        long callbackTimestamp = await firstFrame.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        geometrySubmissionMilliseconds = Stopwatch.GetElapsedTime(geometrySubmissionTimestamp, callbackTimestamp).TotalMilliseconds;
        Interlocked.CompareExchange(ref firstGeometryRender, null, firstFrame);
        lifecycleSamples.AddRange(await NvidiaSmiTelemetry.CaptureAsync("after-geometry-submission-first-render-callback", cancellationToken));
    }

    private ValueTask<BenchmarkOutput?> ExecuteAsync(CancellationToken cancellationToken) => new(ExecuteOnDispatcherAsync(cancellationToken));

    private async Task<BenchmarkOutput?> ExecuteOnDispatcherAsync(CancellationToken cancellationToken)
    {
        try
        {
            Task<BenchmarkOutput?> operation = await dispatcher.InvokeAsync(
                () => RunFrameWindowAsync(cancellationToken), DispatcherPriority.Normal, cancellationToken).Task.ConfigureAwait(false);
            return await operation.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"WPF render-interval dispatch failed: {exception}", exception);
        }
    }

    private async Task<BenchmarkOutput?> RunFrameWindowAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!dispatcher.CheckAccess()) throw new InvalidOperationException("Camera animation must execute on the WPF dispatcher.");
        int callIndex = Interlocked.Increment(ref invocationCount);
        bool isWarmup = callIndex <= (options.WarmupSeconds > 0 ? 1 : 0);
        double seconds = isWarmup ? options.WarmupSeconds : options.MeasurementSeconds;
        ApplyCameraState(initialCameraState);
        var frameCallbacks = new ConcurrentQueue<long>();
        var durationTimer = Stopwatch.StartNew();
        Volatile.Write(ref activeFrameStartTimestamp, Stopwatch.GetTimestamp());
        Interlocked.Exchange(ref activeFrameCallbacks, frameCallbacks);
        trajectoryStartTimestamp = Stopwatch.GetTimestamp();
        EventHandler cameraHandler = compositionRenderingHandler;
        CompositionTarget.Rendering += cameraHandler;
        var telemetryStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var renderFailure = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref activeRenderFailure, renderFailure);
        var telemetryTask = PollTelemetryAsync(telemetryStop.Token);
        try
        {
            Task interval = Task.Delay(TimeSpan.FromSeconds(seconds), cancellationToken);
            Task completed = await Task.WhenAny(interval, renderFailure.Task);
            if (completed == renderFailure.Task)
                throw new InvalidOperationException("Rendering failed during the measured interval.", await renderFailure.Task);
            await interval;
        }
        finally
        {
            durationTimer.Stop();
            CompositionTarget.Rendering -= cameraHandler;
            Interlocked.Exchange(ref activeFrameCallbacks, null);
            Interlocked.CompareExchange(ref activeRenderFailure, null, renderFailure);
            telemetryStop.Cancel();
            try { await telemetryTask; }
            catch (OperationCanceledException) when (telemetryStop.IsCancellationRequested) { }
            telemetryStop.Dispose();
        }

        cancellationToken.ThrowIfCancellationRequested();
        long[] callbackTicks = frameCallbacks.ToArray();
        double[] frameIntervals = callbackTicks.Skip(1)
            .Select((tick, index) => Stopwatch.GetElapsedTime(callbackTicks[index], tick).TotalMilliseconds).ToArray();
        double elapsedMilliseconds = durationTimer.Elapsed.TotalMilliseconds;
        var statistics = GpuFrameStatistics.FromSamples(frameIntervals, elapsedMilliseconds, observedFrameCount: callbackTicks.Length);
        if (!isWarmup)
        {
            var telemetry = await NvidiaSmiTelemetry.CaptureAsync("active-rendering-final-sample", cancellationToken);
            var detail = new GpuBenchmarkIteration(options.CameraScenario, DescribeTrajectory(options.CameraScenario), callbackTicks.Length,
                elapsedMilliseconds, FrameTimeObservation, statistics, telemetryTask.Result.Concat(telemetry).ToArray());
            return new BenchmarkOutput(actualWidth, actualHeight, preparedMesh.Mesh.VertexCount, preparedMesh.Mesh.TriangleCount,
                preparedMesh.RenderingData.EstimatedBufferBytes, FingerprintAlgorithm: "sha256-little-endian-v1",
                ContentFingerprint: preparedMesh.Fingerprint, ValidationPassed: true,
                GpuDetails: JsonSerializer.SerializeToElement(detail, ExtensionJsonOptions));
        }
        return new BenchmarkOutput(actualWidth, actualHeight, preparedMesh.Mesh.VertexCount, preparedMesh.Mesh.TriangleCount,
            preparedMesh.RenderingData.EstimatedBufferBytes, FingerprintAlgorithm: "sha256-little-endian-v1",
            ContentFingerprint: preparedMesh.Fingerprint, ValidationPassed: true);
    }

    private async Task<IReadOnlyList<GpuTelemetrySample>> PollTelemetryAsync(CancellationToken cancellationToken)
    {
        var samples = new ConcurrentQueue<GpuTelemetrySample>();
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                foreach (var sample in await NvidiaSmiTelemetry.CaptureAsync("active-rendering", cancellationToken))
                    samples.Enqueue(sample with { SamplingIntervalMilliseconds = options.TelemetryIntervalMilliseconds });
                await Task.Delay(options.TelemetryIntervalMilliseconds, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
        }
        return samples.ToArray();
    }

    private ValueTask<BenchmarkOutput?> ValidateOutputAsync(BenchmarkOutput? output, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (output is null || output.GpuDetails is not { } details || details.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("GPU measurement did not contain frame telemetry details.");
        var frameInfo = details.GetProperty("frameStatistics");
        int callbackCount = frameInfo.GetProperty("frameCount").GetInt32();
        var frameTimes = frameInfo.GetProperty("frameTimesMilliseconds");
        if (callbackCount < 2 || frameTimes.GetArrayLength() < 1)
            throw new InvalidDataException("GPU measurement did not observe enough completed render callbacks for frame-time statistics.");
        if (output.ContentFingerprint != preparedMesh.Fingerprint || output.VertexCount != preparedMesh.Mesh.VertexCount || output.TriangleCount != preparedMesh.Mesh.TriangleCount)
            throw new InvalidDataException("GPU result mesh identity or counts differ from the prepared source mesh.");
        return ValueTask.FromResult<BenchmarkOutput?>(output with { ValidationPassed = true });
    }

    private async ValueTask CleanupAsync()
    {
        if (cleanupStarted) return;
        cleanupStarted = true;
        if (!dispatcher.CheckAccess())
        {
            await dispatcher.InvokeAsync(CleanupOnDispatcherAsync, DispatcherPriority.Send).Task.Unwrap().ConfigureAwait(false);
            return;
        }
        await CleanupOnDispatcherAsync();
    }

    public async ValueTask DisposeAsync() => await CleanupAsync();

    private async Task CleanupOnDispatcherAsync()
    {
        if (model is not null)
        {
            try
            {
                var removedFrame = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
                Interlocked.Exchange(ref firstGeometryRender, removedFrame);
                viewport.Items.Remove(model);
                model.Geometry = null;
                viewport.RenderHost?.InvalidateRender();
                await removedFrame.Task.WaitAsync(TimeSpan.FromSeconds(5));
                lifecycleSamples.AddRange(await NvidiaSmiTelemetry.CaptureAsync("after-geometry-removal", CancellationToken.None));
            }
            catch (Exception exception)
            {
                cleanupFailures.Add($"Geometry removal observation: {exception.Message}");
            }
        }
        try
        {
            window.Content = null;
        }
        catch (Exception exception)
        {
            cleanupFailures.Add($"Viewport unload: {exception.Message}");
        }
        viewport.OnRendered -= renderedHandler;
        viewport.RenderExceptionOccurred -= renderExceptionHandler;
        window.Closed -= windowClosedHandler;
        CompositionTarget.Rendering -= compositionRenderingHandler;
        effectsManagerDisposalAttempted();
        try { effectsManager.Dispose(); }
        catch (Exception exception) { cleanupFailures.Add($"Effects manager disposal: {exception.Message}"); }
        try { lifecycleSamples.AddRange(await NvidiaSmiTelemetry.CaptureAsync("after-renderer-disposal", CancellationToken.None)); }
        catch (Exception exception) { cleanupFailures.Add($"Post-disposal telemetry: {exception.Message}"); }

        cleanupSucceeded = cleanupFailures.Count == 0;
        var meshMetadata = new GpuMeshMetadata(preparedMesh.Scenario.ScenarioId, preparedMesh.Scenario.Dataset,
            preparedMesh.Scenario.Width, preparedMesh.Scenario.Height, preparedMesh.Scenario.Depth, preparedMesh.Scenario.Spacing,
            new(1, 0, 0), new(0, 1, 0), new(0, 0, 1), preparedMesh.Scenario.IsoValue,
            preparedMesh.Mesh.VertexCount, preparedMesh.Mesh.TriangleCount,
            GpuMeshComplexity.Classify(preparedMesh.Mesh.VertexCount, preparedMesh.Mesh.TriangleCount),
            "sha256-little-endian-v1", preparedMesh.Fingerprint,
            EstimateSourceMeshBytes(preparedMesh.Mesh), preparedMesh.RenderingData.EstimatedBufferBytes,
            preparedMesh.Scenario.MaximumVertices, preparedMesh.Scenario.MaximumTriangles, preparedMesh.Scenario.MaximumVoxelBytes);
        finalMetadata = new("Geometry submission to first Helix render-host callback; CPU preparation, scene graph update and callback scheduling included, not pure GPU upload/presentation.",
            FrameTimeObservation, FrameRateLimiting, options.RenderingWidth, options.RenderingHeight, actualWidth, actualHeight,
            preparedMesh.SyntheticFieldGenerationMilliseconds, preparedMesh.Mc33ExtractionMilliseconds,
            preparedMesh.TriangleMeshConversionMilliseconds, preparedMesh.HelixGeometryPreparationMilliseconds,
            modelCreationMilliseconds, rendererInitializationMilliseconds, geometrySubmissionMilliseconds,
            meshMetadata, adapterMetadata ?? new("unavailable", "unavailable", null, null, null, null,
                "Direct3D 11 / HelixToolkit.Wpf.SharpDX 3.1.2", false, options.PreferredAdapter, null), lifecycleSamples.ToArray(),
            cleanupSucceeded, cleanupFailures.ToArray());

        if (!cleanupSucceeded) throw new InvalidOperationException(string.Join("; ", cleanupFailures));
    }

    private void OnRendered(object? sender, EventArgs args)
    {
        long timestamp = Stopwatch.GetTimestamp();
        if (timestamp >= Volatile.Read(ref activeFrameStartTimestamp)) Volatile.Read(ref activeFrameCallbacks)?.Enqueue(timestamp);
        Volatile.Read(ref firstGeometryRender)?.TrySetResult(timestamp);
    }

    private void OnWindowClosed(object? sender, EventArgs args)
    {
        var exception = new InvalidOperationException("The benchmark rendering window closed before the run completed.");
        Volatile.Read(ref firstGeometryRender)?.TrySetException(exception);
        Volatile.Read(ref activeRenderFailure)?.TrySetResult(exception);
    }

    private void OnRenderException(object? sender, HelixToolkit.SharpDX.Utilities.RelayExceptionEventArgs args)
    {
        var exception = args.Exception;
        Volatile.Read(ref firstGeometryRender)?.TrySetException(exception);
        Volatile.Read(ref activeRenderFailure)?.TrySetResult(exception);
    }

    private void UpdateCameraTrajectory(object? sender, EventArgs args)
    {
        if (camera is null) return;
        try
        {
            double elapsedSeconds = Stopwatch.GetElapsedTime(trajectoryStartTimestamp).TotalSeconds;
            if (options.CameraScenario != "stationary")
            {
                CameraState state = options.CameraScenario switch
                {
                    "rotation" => CameraNavigationCalculator.Orbit(initialCameraState, elapsedSeconds * 60, 0),
                    "zoom" => CameraNavigationCalculator.Zoom(initialCameraState, elapsedSeconds * 120, modelRadius),
                    "pan" => CameraNavigationCalculator.Pan(initialCameraState, elapsedSeconds * 60, elapsedSeconds * 30, actualWidth, actualHeight),
                    _ => initialCameraState
                };
                ApplyCameraState(state);
            }
            viewport.RenderHost?.InvalidateRender();
        }
        catch (Exception exception)
        {
            Volatile.Read(ref activeRenderFailure)?.TrySetResult(exception);
        }
    }

    private void ApplyCameraState(CameraState state)
    {
        if (camera is null) return;
        camera.Position = ToPoint(state.Position);
        camera.LookDirection = ToVector(state.LookDirection);
        camera.UpDirection = ToVector(state.UpDirection);
        camera.NearPlaneDistance = state.NearPlaneDistance;
        camera.FarPlaneDistance = state.FarPlaneDistance;
        camera.FieldOfView = state.FieldOfView;
    }

    private static WpfPoint3D ToPoint(ResearchVector3D value) => new(value.X, value.Y, value.Z);
    private static WpfVector3D ToVector(ResearchVector3D value) => new(value.X, value.Y, value.Z);

    private static string DescribeTrajectory(string cameraScenario) => cameraScenario switch
    {
        "stationary" => "Fixed initial camera state.",
        "rotation" => "Absolute elapsed-time orbit: CameraNavigationCalculator.Orbit(initial, elapsedSeconds * 60, 0).",
        "zoom" => "Absolute elapsed-time zoom: CameraNavigationCalculator.Zoom(initial, elapsedSeconds * 120, modelRadius).",
        "pan" => "Absolute elapsed-time pan: CameraNavigationCalculator.Pan(initial, elapsedSeconds * 60, elapsedSeconds * 30, viewportWidth, viewportHeight).",
        _ => throw new ArgumentOutOfRangeException(nameof(cameraScenario))
    };

    private static long EstimateSourceMeshBytes(TriangleMesh mesh) => checked((long)mesh.VertexCount * 6 * sizeof(double) + (long)mesh.TriangleCount * 3 * sizeof(int));

}
