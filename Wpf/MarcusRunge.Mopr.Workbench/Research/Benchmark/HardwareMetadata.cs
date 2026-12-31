using System.Runtime.InteropServices;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public sealed record HardwareMetadataOverrides
{
    public string? SdkVersion { get; init; }
    public string? CpuModel { get; init; }
    public long? InstalledRamBytes { get; init; }
    public long? AvailableRamBytes { get; init; }
    public string? GpuModel { get; init; }
    public string? GpuDriver { get; init; }
    public string? DisplayResolution { get; init; }
    public string? RenderingResolution { get; init; }
    public string? PowerProfile { get; init; }

    public void Validate()
    {
        ValidateText(SdkVersion, nameof(SdkVersion), 64);
        ValidateText(CpuModel, nameof(CpuModel), 160);
        ValidateText(GpuModel, nameof(GpuModel), 160);
        ValidateText(GpuDriver, nameof(GpuDriver), 80);
        ValidateText(PowerProfile, nameof(PowerProfile), 80);
        ValidateResolution(DisplayResolution, nameof(DisplayResolution));
        ValidateResolution(RenderingResolution, nameof(RenderingResolution));
        if (InstalledRamBytes is <= 0) throw new ArgumentOutOfRangeException(nameof(InstalledRamBytes));
        if (AvailableRamBytes is < 0) throw new ArgumentOutOfRangeException(nameof(AvailableRamBytes));
        if (InstalledRamBytes.HasValue && AvailableRamBytes > InstalledRamBytes)
            throw new ArgumentException("Available RAM cannot exceed installed RAM.", nameof(AvailableRamBytes));
    }

    private static void ValidateText(string? value, string name, int maximumLength)
    {
        if (value is not null && (string.IsNullOrWhiteSpace(value) || value.Length > maximumLength || value.Any(char.IsControl)))
            throw new ArgumentException($"{name} must be a non-empty value of at most {maximumLength} printable characters.", name);
    }

    private static void ValidateResolution(string? value, string name)
    {
        if (value is null) return;
        var parts = value.Split('x');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int width) || !int.TryParse(parts[1], out int height) || width <= 0 || height <= 0 || width > 100_000 || height > 100_000)
            throw new ArgumentException("Resolution must have the form WIDTHxHEIGHT with positive dimensions.", name);
    }
}

public sealed record HardwareMetadata(
    string OperatingSystem,
    string RuntimeVersion,
    string RuntimeArchitecture,
    string BuildConfiguration,
    int LogicalProcessorCount,
    string? SdkVersion,
    string? CpuModel,
    long? InstalledRamBytes,
    long? AvailableRamBytes,
    string? GpuModel,
    string? GpuDriver,
    string? DisplayResolution,
    string? RenderingResolution,
    string? PowerProfile)
{
    public static HardwareMetadata Collect(HardwareMetadataOverrides? overrides = null)
    {
        overrides ??= new HardwareMetadataOverrides();
        overrides.Validate();
        var memory = System.OperatingSystem.IsWindows() ? ReadWindowsMemory() : (Total: (long?)null, Available: (long?)null);
        long? installedRam = overrides.InstalledRamBytes ?? memory.Total;
        long? availableRam = overrides.AvailableRamBytes ?? memory.Available;
        if (installedRam.HasValue && availableRam > installedRam)
            throw new ArgumentException("Available RAM cannot exceed installed RAM after applying detected and supplied metadata.");
        return new(
            RuntimeInformation.OSDescription,
            Environment.Version.ToString(),
            RuntimeInformation.ProcessArchitecture.ToString(),
#if DEBUG
            "Debug",
#else
            "Release",
#endif
            Environment.ProcessorCount,
            overrides.SdkVersion,
            overrides.CpuModel ?? NonEmpty(Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER")),
            installedRam,
            availableRam,
            overrides.GpuModel,
            overrides.GpuDriver,
            overrides.DisplayResolution,
            overrides.RenderingResolution,
            overrides.PowerProfile);
    }

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static (long? Total, long? Available) ReadWindowsMemory()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        return GlobalMemoryStatusEx(ref status) ? ((long)status.TotalPhysical, (long)status.AvailablePhysical) : (null, null);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
