using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;

internal static class NvidiaSmiTelemetry
{
    private static readonly string[] QueryFields = ["name", "driver_version", "utilization.gpu", "memory.used", "memory.total"];

    public static async Task<IReadOnlyList<GpuTelemetrySample>> CaptureAsync(string phase, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phase);
        cancellationToken.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "nvidia-smi",
                Arguments = $"--query-gpu={string.Join(',', QueryFields)} --format=csv,noheader,nounits",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            },
            EnableRaisingEvents = true
        };
        bool started = false;
        try
        {
            started = process.Start();
            if (!started) return [Unavailable(phase, "nvidia-smi did not start.")];
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            Task<string> errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            string output = await outputTask.ConfigureAwait(false);
            string error = await errorTask.ConfigureAwait(false);
            if (process.ExitCode != 0) return [Unavailable(phase, $"nvidia-smi exited with code {process.ExitCode}: {Trim(error)}")];
            var samples = new List<GpuTelemetrySample>();
            foreach (string line in output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] fields = ParseCsv(line);
                if (fields.Length != QueryFields.Length) return [Unavailable(phase, "nvidia-smi returned an unexpected CSV record.")];
                double? utilization = ParseDouble(fields[2]);
                long? usedBytes = ParseMiB(fields[3]);
                long? totalBytes = ParseMiB(fields[4]);
                string? missing = utilization is null || usedBytes is null || totalBytes is null ? "One or more nvidia-smi fields were unavailable." : null;
                samples.Add(new(phase, DateTimeOffset.UtcNow, "nvidia-smi", "system-wide-per-adapter",
                    EmptyToNull(fields[0]), EmptyToNull(fields[1]), null, utilization, usedBytes, totalBytes, null, missing));
            }
            return samples.Count == 0 ? [Unavailable(phase, "nvidia-smi returned no GPU adapters.")] : samples;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return [Unavailable(phase, "nvidia-smi query exceeded the 3-second telemetry timeout.")];
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            return [Unavailable(phase, $"nvidia-smi is unavailable: {exception.Message}")];
        }
        catch (IOException exception)
        {
            return [Unavailable(phase, $"nvidia-smi output could not be read: {exception.Message}")];
        }
        finally
        {
            if (started && !process.HasExited)
            {
                try { process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
    }

    private static GpuTelemetrySample Unavailable(string phase, string reason) =>
        new(phase, DateTimeOffset.UtcNow, "nvidia-smi", "system-wide-per-adapter", null, null, null, null, null, null, null, reason);

    private static string[] ParseCsv(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char current = line[i];
            if (current == '"' && quoted && i + 1 < line.Length && line[i + 1] == '"')
            {
                field.Append('"');
                i++;
            }
            else if (current == '"') quoted = !quoted;
            else if (current == ',' && !quoted)
            {
                fields.Add(field.ToString().Trim());
                field.Clear();
            }
            else field.Append(current);
        }
        fields.Add(field.ToString().Trim());
        return fields.ToArray();
    }

    private static double? ParseDouble(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) && double.IsFinite(result) ? result : null;

    private static long? ParseMiB(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) && double.IsFinite(result) && result >= 0
            ? checked((long)Math.Round(result * 1024 * 1024, MidpointRounding.ToEven))
            : null;

    private static string? EmptyToNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
    private static string Trim(string value) => value.Length > 300 ? value[..300] : value;
}
