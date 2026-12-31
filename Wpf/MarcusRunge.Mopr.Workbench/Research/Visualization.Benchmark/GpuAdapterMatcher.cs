namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;

public static class GpuAdapterMatcher
{
    public static bool? Matches(string? configuredPreferredAdapter, string detectedActiveAdapter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(detectedActiveAdapter);
        if (configuredPreferredAdapter is null) return null;
        if (string.IsNullOrWhiteSpace(configuredPreferredAdapter)) throw new ArgumentException("Preferred adapter must not be empty.", nameof(configuredPreferredAdapter));
        return string.Equals(configuredPreferredAdapter, detectedActiveAdapter, StringComparison.OrdinalIgnoreCase);
    }
}
