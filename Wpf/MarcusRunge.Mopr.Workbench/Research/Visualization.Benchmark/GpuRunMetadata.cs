using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Benchmark;

public sealed record GpuMeshMetadata(
    string ScenarioId,
    string Dataset,
    int SourceWidth,
    int SourceHeight,
    int SourceDepth,
    Vector3D VoxelSpacing,
    Vector3D OrientationX,
    Vector3D OrientationY,
    Vector3D OrientationZ,
    double IsoValue,
    int VertexCount,
    int TriangleCount,
    string MeasuredComplexityCategory,
    string FingerprintAlgorithm,
    string MeshFingerprint,
    long EstimatedSourceMeshBytes,
    long EstimatedRenderingBufferBytes,
    int MaximumVertices,
    int MaximumTriangles,
    long MaximumVoxelBytes);

public sealed record GpuBenchmarkRunMetadata(
    string MeasurementBoundary,
    string FrameTimeObservation,
    string FrameRateLimiting,
    int RequestedRenderingWidth,
    int RequestedRenderingHeight,
    int ActualRenderingWidth,
    int ActualRenderingHeight,
    double SyntheticFieldGenerationMilliseconds,
    double Mc33ExtractionMilliseconds,
    double CpuMeshConversionMilliseconds,
    double HelixGeometryPreparationMilliseconds,
    double RenderingModelCreationMilliseconds,
    double RendererInitializationToFirstRenderCallbackMilliseconds,
    double GeometrySubmissionToFirstRenderCallbackMilliseconds,
    GpuMeshMetadata Mesh,
    GpuAdapterMetadata Adapter,
    IReadOnlyList<GpuTelemetrySample> LifecycleTelemetrySamples,
    bool CleanupSucceeded,
    IReadOnlyList<string> CleanupFailures);

public sealed record GpuBenchmarkIteration(
    string CameraScenario,
    string CameraTrajectory,
    int FrameCount,
    double MeasurementDurationMilliseconds,
    string FrameTimeObservation,
    GpuFrameStatistics FrameStatistics,
    IReadOnlyList<GpuTelemetrySample> TelemetrySamples);
