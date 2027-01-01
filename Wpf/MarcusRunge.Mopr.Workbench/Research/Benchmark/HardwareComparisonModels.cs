namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public sealed record HardwareComparisonResult(
    int SchemaVersion,
    DateTimeOffset ComparedAtUtc,
    HardwareMetadata MachineA,
    HardwareMetadata MachineB,
    HardwareComparisonScenario ScenarioA,
    HardwareComparisonScenario ScenarioB,
    string Category,
    string CompatibilityStatus,
    bool WorkloadEquivalent,
    bool MeasurementProtocolEquivalent,
    IReadOnlyList<string> IncompatibilityReasons,
    CpuComparisonMetrics? Cpu,
    GpuCallbackComparisonMetrics? GpuCallbacks,
    StabilityComparisonMetrics? Stability,
    IReadOnlyList<string> MeasurementLimitations);

public sealed record HardwareComparisonScenario(string ScenarioId, string Workload, string Dataset);

public sealed record CpuComparisonMetrics(
    double? MedianElapsedMillisecondsA,
    double? MedianElapsedMillisecondsB,
    double? MedianAbsoluteDeviationMillisecondsA,
    double? MedianAbsoluteDeviationMillisecondsB,
    int SuccessfulMeasurementsA,
    int SuccessfulMeasurementsB,
    int RequestedMeasurementsA,
    int RequestedMeasurementsB,
    int CompletedMeasurementsA,
    int CompletedMeasurementsB,
    double? RatioBtoA);

public sealed record GpuAdapterComparisonMetadata(
    string? AdapterName,
    string? AdapterIdentifier,
    string? DriverVersion,
    bool? ActiveAdapterVerified,
    string? ConfiguredPreferredAdapter,
    bool? PreferredAdapterMatched);

public sealed record GpuCallbackComparisonMetrics(
    GpuAdapterComparisonMetadata AdapterA,
    GpuAdapterComparisonMetadata AdapterB,
    int? RenderingWidthA,
    int? RenderingHeightA,
    int? RenderingWidthB,
    int? RenderingHeightB,
    string? CameraScenarioA,
    string? CameraScenarioB,
    string? MeshFingerprintA,
    string? MeshFingerprintB,
    int? VertexCountA,
    int? VertexCountB,
    int? TriangleCountA,
    int? TriangleCountB,
    int? FrameCallbackCountA,
    int? FrameCallbackCountB,
    double? MedianCallbackIntervalMillisecondsA,
    double? MedianCallbackIntervalMillisecondsB,
    double? P95CallbackIntervalMillisecondsA,
    double? P95CallbackIntervalMillisecondsB,
    double? P99CallbackIntervalMillisecondsA,
    double? P99CallbackIntervalMillisecondsB,
    double? CallbackFrequencyPerSecondA,
    double? CallbackFrequencyPerSecondB,
    string? FrameRateLimitingA,
    string? FrameRateLimitingB);

public sealed record StabilityComparisonMetrics(
    string? ExecutionProfileA,
    string? ExecutionProfileB,
    int? RequestedCyclesA,
    int? RequestedCyclesB,
    int? CompletedCyclesA,
    int? CompletedCyclesB,
    int? SuccessfulCyclesA,
    int? SuccessfulCyclesB,
    int? FailedCyclesA,
    int? FailedCyclesB,
    int? CancelledCyclesA,
    int? CancelledCyclesB,
    string? GarbageCollectionModeA,
    string? GarbageCollectionModeB,
    long? PostCleanupManagedHeapGrowthBytesA,
    long? PostCleanupManagedHeapGrowthBytesB,
    long? PostCleanupPrivateMemoryGrowthBytesA,
    long? PostCleanupPrivateMemoryGrowthBytesB,
    double? ManagedHeapTheilSenGrowthBytesPerCycleA,
    double? ManagedHeapTheilSenGrowthBytesPerCycleB,
    double? PrivateMemoryTheilSenGrowthBytesPerCycleA,
    double? PrivateMemoryTheilSenGrowthBytesPerCycleB);
