using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using HelixToolkit.SharpDX;
using HelixToolkit.Wpf.SharpDX;
using MarcusRunge.Mopr.Workbench.Research.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;
using MarcusRunge.Mopr.Workbench.Research.Volume;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        GpuBenchmarkOptions options;
        GpuMeshScenario meshScenario;
        bool stabilityMode = args.Contains("--stability", StringComparer.Ordinal);
        try
        {
            if (args.Length == 1 && args[0] == "--list")
            {
                foreach (var scenario in GpuMeshScenarioCatalog.All)
                    Console.WriteLine($"{scenario.ScenarioId}\t{scenario.Dataset}\t{scenario.Width}x{scenario.Height}x{scenario.Depth}");
                return 0;
            }
            options = ParseArguments(args);
            options.Validate();
            meshScenario = stabilityMode && GpuStabilityWorkloads.IsCpuScenario(options.ScenarioId)
                ? GpuStabilityWorkloads.GetCpuMesh(options.ScenarioId)
                : GpuMeshScenarioCatalog.Get(options.ScenarioId);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException)
        {
            Console.Error.WriteLine(exception.Message);
            Console.Error.WriteLine("Usage: mopr-visualization-benchmark --scenario <gpu.id> [--camera stationary|rotation|zoom|pan] [--width 1920] [--height 1080] [--warmup-seconds 2] [--duration-seconds 5] [--repetitions 1] [--telemetry-interval-ms 500] [--preferred-adapter <exact-active-name>] [--output-directory <directory>]");
            Console.Error.WriteLine("Use --list to enumerate mesh scenarios. Large scenarios run only when explicitly selected.");
            return 2;
        }

        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += cancelHandler;
        if (stabilityMode)
            return RunStabilityModeAsync(options, meshScenario, args, cancellation.Token, cancelHandler).GetAwaiter().GetResult();

        var initialTelemetry = NvidiaSmiTelemetry.CaptureAsync("before-renderer-initialization", CancellationToken.None).GetAwaiter().GetResult();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var effectsManager = new DefaultEffectsManager();
        var viewport = new Viewport3DX
        {
            EffectsManager = effectsManager,
            Width = options.RenderingWidth,
            Height = options.RenderingHeight
        };
        var window = new Window
        {
            Title = "MOPR research GPU benchmark",
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = true,
            Left = 0,
            Top = 0,
            Width = options.RenderingWidth,
            Height = options.RenderingHeight,
            Content = viewport
        };
        viewport.Items.Add(new DirectionalLight3D { Color = System.Windows.Media.Colors.White, Direction = new(-0.7, -0.6, -1) });
        app.MainWindow = window;

        var rendererFirstCallback = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler renderedHandler = (_, _) =>
        {
            if (viewport.RenderHost is { } host &&
                Convert.ToInt32(host.ActualWidth, CultureInfo.InvariantCulture) == options.RenderingWidth &&
                Convert.ToInt32(host.ActualHeight, CultureInfo.InvariantCulture) == options.RenderingHeight)
                rendererFirstCallback.TrySetResult(System.Diagnostics.Stopwatch.GetTimestamp());
        };
        EventHandler<HelixToolkit.SharpDX.Utilities.RelayExceptionEventArgs> renderExceptionHandler = (_, eventArgs) =>
            rendererFirstCallback.TrySetException(eventArgs.Exception);
        EventHandler closedHandler = (_, _) => rendererFirstCallback.TrySetException(new InvalidOperationException("GPU benchmark window closed during renderer initialization."));
        viewport.OnRendered += renderedHandler;
        viewport.RenderExceptionOccurred += renderExceptionHandler;
        window.Closed += closedHandler;
        long rendererStartTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();

        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool effectsManagerDisposalAttempted = false;
        window.Loaded += async (_, _) =>
        {
            int exitCode = 1;
            try
            {
                var benchmarkScenario = CreateBenchmarkScenario(meshScenario, options);
                var plan = new BenchmarkRunPlan(benchmarkScenario, async token =>
                {
                    var prepared = await GpuMeshFactory.CreateAsync(meshScenario, token).ConfigureAwait(false);
                    return await GpuViewportBenchmarkSession.CreateAsync(window, viewport, effectsManager, prepared,
                        options, initialTelemetry, rendererFirstCallback.Task, rendererStartTimestamp,
                        () => effectsManagerDisposalAttempted = true, token).ConfigureAwait(false);
                }, SchemaVersion: 3);
                var result = await new BenchmarkRunner().RunAsync(plan, cancellation.Token);
                string outputDirectory = Path.GetFullPath(options.OutputDirectory ?? "benchmark-results");
                Directory.CreateDirectory(outputDirectory);
                string resultPath = Path.Combine(outputDirectory, $"{benchmarkScenario.ScenarioId}-{result.TimestampUtc:yyyyMMddTHHmmssfffZ}.json");
                await BenchmarkJson.WriteAsync(resultPath, result, CancellationToken.None);
                Console.WriteLine($"{result.Summary.SuccessfulMeasurements}/{result.Summary.RequestedMeasurements} repetitions succeeded; failures={result.Summary.FailureCount}; cancellations={result.Summary.CancellationCount}; complete={result.Summary.IsComplete}. Results: {resultPath}");
                Console.WriteLine("Frame samples are Helix render-host callbacks, not GPU completion or physical display presentations. GPU utilization/VRAM data, when present, are nvidia-smi system-wide per-adapter observations.");
                exitCode = result.Summary.CancellationCount > 0 ? 130 : result.IsSuccessful ? 0 : 1;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
            }
            finally
            {
                viewport.OnRendered -= renderedHandler;
                viewport.RenderExceptionOccurred -= renderExceptionHandler;
                window.Closed -= closedHandler;
                if (!effectsManagerDisposalAttempted)
                {
                    try
                    {
                        window.Content = null;
                        effectsManagerDisposalAttempted = true;
                        effectsManager.Dispose();
                    }
                    catch (Exception exception) { Console.Error.WriteLine($"Effects manager cleanup failed: {exception}"); exitCode = 1; }
                }
                if (window.IsVisible) window.Close();
                Console.CancelKeyPress -= cancelHandler;
                completion.TrySetResult(exitCode);
                app.Shutdown(exitCode);
            }
        };

        app.Run(window);
        return completion.Task.GetAwaiter().GetResult();
    }

    private static GpuBenchmarkOptions ParseArguments(string[] arguments)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < arguments.Length; i++)
        {
            string name = arguments[i];
            if (name == "--stability")
            {
                values.Add(name, "true");
                continue;
            }
            if (name is not ("--scenario" or "--camera" or "--width" or "--height" or "--warmup-seconds" or "--duration-seconds" or "--repetitions" or "--telemetry-interval-ms" or "--preferred-adapter" or "--output-directory" or "--profile" or "--cycles" or "--gc-mode"))
                throw new ArgumentException($"Unknown option '{name}'.");
            if (++i >= arguments.Length || arguments[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException($"Option '{name}' requires a value.");
            values.Add(name, arguments[i]);
        }
        string Required(string name) => values.TryGetValue(name, out string? value) ? value : throw new ArgumentException($"Specify {name}.");
        int Integer(string name, int fallback) => values.TryGetValue(name, out string? value)
            ? int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture) : fallback;
        double Number(string name, double fallback) => values.TryGetValue(name, out string? value)
            ? double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture) : fallback;
        return new(Required("--scenario"), values.GetValueOrDefault("--camera", "stationary"), Integer("--width", 1920), Integer("--height", 1080),
            Number("--warmup-seconds", 2), Number("--duration-seconds", 5), Integer("--repetitions", 1),
            Integer("--telemetry-interval-ms", 500), values.GetValueOrDefault("--preferred-adapter"), values.GetValueOrDefault("--output-directory"));
    }

    private static async Task<int> RunStabilityModeAsync(GpuBenchmarkOptions options, GpuMeshScenario mesh, string[] arguments,
        CancellationToken cancellationToken, ConsoleCancelEventHandler cancelHandler)
    {
        string profile = GetArgument(arguments, "--profile") ?? "standard";
        int cycles = GetArgument(arguments, "--cycles") is { } cycleText
            ? int.Parse(cycleText, NumberStyles.None, CultureInfo.InvariantCulture)
            : profile switch { "smoke" => 3, "standard" => 20, "extended" => 100, "custom" => throw new ArgumentException("Custom profile requires --cycles."), _ => throw new ArgumentException("Unknown execution profile.") };
        string gcMode = GetArgument(arguments, "--gc-mode") ?? "natural";
        string outputDirectory = Path.GetFullPath(options.OutputDirectory ?? "benchmark-results");
        Directory.CreateDirectory(outputDirectory);
        BenchmarkRunResult result;
        if (GpuStabilityWorkloads.IsCpuScenario(options.ScenarioId))
        {
            var scenario = GpuStabilityWorkloads.CreateScenario(mesh, options.ScenarioId);
            result = await new StabilityRunner().RunAsync(scenario, cycles, gcMode,
                (_, token) => GpuStabilityWorkloads.SetupCpuAsync(options.ScenarioId, mesh, token), profile, cancellationToken);
        }
        else
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var window = new Window
            {
                Title = "MOPR research GPU stability benchmark",
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = true,
                Left = 0,
                Top = 0,
                Width = options.RenderingWidth,
                Height = options.RenderingHeight
            };
            app.MainWindow = window;
            var completion = new TaskCompletionSource<BenchmarkRunResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            window.Loaded += async (_, _) =>
            {
                try
                {
                    var scenario = CreateBenchmarkScenario(mesh, options with { Repetitions = cycles });
                    var stabilityOptions = options with { WarmupSeconds = 0 };
                    var gpuResult = await new StabilityRunner().RunAsync(scenario, cycles, gcMode,
                        (_, token) => GpuStabilitySessionFactory.CreateAsync(window, mesh, stabilityOptions, token), profile, cancellationToken);
                    completion.TrySetResult(gpuResult);
                }
                catch (Exception exception) { completion.TrySetException(exception); }
                finally
                {
                    if (window.IsVisible) window.Close();
                    app.Shutdown();
                }
            };
            app.Run(window);
            result = await completion.Task;
        }

        string outputPath = Path.Combine(outputDirectory, $"{options.ScenarioId}-{result.TimestampUtc:yyyyMMddTHHmmssfffZ}.json");
        await BenchmarkJson.WriteAsync(outputPath, result, CancellationToken.None);
        Console.WriteLine($"{result.StabilityMetadata!.Value.GetProperty("successfulCycleCount").GetInt32()}/{cycles} cycles succeeded; failures={result.StabilityMetadata.Value.GetProperty("failedCycleCount").GetInt32()}; cancellations={result.StabilityMetadata.Value.GetProperty("cancelledCycleCount").GetInt32()}; complete={result.IsSuccessful}. Results: {outputPath}");
        Console.CancelKeyPress -= cancelHandler;
        return result.IsSuccessful ? 0 : cancellationToken.IsCancellationRequested ? 130 : 1;
    }

    private static string? GetArgument(string[] arguments, string name)
    {
        int index = Array.IndexOf(arguments, name);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
    }

    private static BenchmarkScenario CreateBenchmarkScenario(GpuMeshScenario mesh, GpuBenchmarkOptions options) => new(
        mesh.ScenarioId, BenchmarkWorkloadKind.Mc33Extraction, $"gpu/{mesh.Dataset}",
        mesh.Width, mesh.Height, mesh.Depth, mesh.Spacing, new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(0, 0, 1),
        "MarchingCubesExtractor + TriangleMeshAdapter + HelixToolkit Viewport3DX",
        IsoValue: mesh.IsoValue, WarmupIterations: options.WarmupSeconds > 0 ? 1 : 0,
        MeasuredIterations: options.Repetitions, MaximumVoxelBytes: mesh.MaximumVoxelBytes,
        MaximumVertices: mesh.MaximumVertices, MaximumTriangles: mesh.MaximumTriangles);
}
