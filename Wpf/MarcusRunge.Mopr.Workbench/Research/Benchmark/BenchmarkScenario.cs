using System.ComponentModel;
using System.Globalization;
using MarcusRunge.Mopr.Workbench.Research.Benchmark.Properties;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using MarcusRunge.Toolbox.Localization.Core;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

[TypeConverter(typeof(EnumDescriptionTypeConverter))]
public enum BenchmarkWorkloadKind
{
    [LocalizedDescription("BenchmarkWorkloadKind_DicomReconstruction", typeof(Resources))]
    DicomReconstruction = 0,
    [LocalizedDescription("BenchmarkWorkloadKind_MprReconstruction", typeof(Resources))]
    MprReconstruction = 1,
    [LocalizedDescription("BenchmarkWorkloadKind_Mc33Extraction", typeof(Resources))]
    Mc33Extraction = 2,
    [LocalizedDescription("BenchmarkWorkloadKind_MeshConversion", typeof(Resources))]
    MeshConversion = 3,
    [LocalizedDescription("BenchmarkWorkloadKind_HelixGeometry", typeof(Resources))]
    HelixGeometry = 4
}

public sealed record BenchmarkScenario(
    string ScenarioId,
    BenchmarkWorkloadKind Workload,
    string Dataset,
    int Width,
    int Height,
    int Depth,
    Vector3D Spacing,
    Vector3D Origin,
    Vector3D OrientationX,
    Vector3D OrientationY,
    Vector3D OrientationZ,
    string Algorithm,
    string? Interpolation = null,
    int OutputWidth = 0,
    int OutputHeight = 0,
    double? IsoValue = null,
    int WarmupIterations = 1,
    int MeasuredIterations = 15,
    long MaximumVoxelBytes = 512L * 1024 * 1024,
    string? Plane = null,
    double? PlanePixelSpacingX = null,
    double? PlanePixelSpacingY = null,
    int MaximumVertices = 1_000_000,
    int MaximumTriangles = 2_000_000)
{
    public long VoxelCount => checked(checked((long)Width * Height) * Depth);
    public long VoxelBytes => checked(VoxelCount * sizeof(short));

    public void Validate()
    {
        if (!Enum.IsDefined(Workload)) throw new ArgumentOutOfRangeException(nameof(Workload));
        if (string.IsNullOrWhiteSpace(ScenarioId) || ScenarioId.Length > 160 || ScenarioId.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_')))
            throw new ArgumentException("Scenario ID must contain only ASCII letters, digits, '.', '-' or '_'.", nameof(ScenarioId));
        if (string.IsNullOrWhiteSpace(Dataset)) throw new ArgumentException("Dataset is required.", nameof(Dataset));
        if (string.IsNullOrWhiteSpace(Algorithm)) throw new ArgumentException("Algorithm is required.", nameof(Algorithm));
        if (Width <= 0 || Height <= 0 || Depth <= 0) throw new ArgumentOutOfRangeException(nameof(Width), "Dataset dimensions must be positive.");
        long voxelCount;
        try { voxelCount = checked(checked((long)Width * Height) * Depth); }
        catch (OverflowException) { throw new ArgumentOutOfRangeException(nameof(Depth), "Dataset voxel count overflowed."); }
        if (voxelCount > Array.MaxLength) throw new ArgumentOutOfRangeException(nameof(Depth), "Dataset exceeds the managed array length limit.");
        if (MaximumVoxelBytes <= 0) throw new ArgumentOutOfRangeException(nameof(MaximumVoxelBytes));
        if (!Spacing.IsFinite || Spacing.X <= 0 || Spacing.Y <= 0 || Spacing.Z <= 0) throw new ArgumentException("Voxel spacing must be finite and positive.", nameof(Spacing));
        if (!Origin.IsFinite) throw new ArgumentException("Dataset origin must be finite.", nameof(Origin));
        _ = new VolumeOrientation(OrientationX, OrientationY, OrientationZ);
        if (WarmupIterations is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(WarmupIterations));
        if (MeasuredIterations is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(MeasuredIterations));
        if (OutputWidth < 0 || OutputHeight < 0 || (OutputWidth == 0) != (OutputHeight == 0)) throw new ArgumentOutOfRangeException(nameof(OutputWidth));
        if (Workload == BenchmarkWorkloadKind.MprReconstruction &&
            (OutputWidth == 0 || Interpolation is not ("nearest" or "trilinear") || Plane is not ("axial" or "coronal" or "sagittal")))
            throw new ArgumentException("MPR scenarios require output dimensions, a standard plane, and nearest or trilinear interpolation.");
        if (Workload == BenchmarkWorkloadKind.MprReconstruction &&
            (!PlanePixelSpacingX.HasValue || !PlanePixelSpacingY.HasValue ||
             !double.IsFinite(PlanePixelSpacingX.Value) || PlanePixelSpacingX <= 0 ||
             !double.IsFinite(PlanePixelSpacingY.Value) || PlanePixelSpacingY <= 0))
            throw new ArgumentException("MPR scenarios require finite positive plane pixel spacing.");
        if (Workload == BenchmarkWorkloadKind.Mc33Extraction && IsoValue is null)
            throw new ArgumentException("MC33 scenarios require an isovalue.", nameof(IsoValue));
        if (MaximumVertices < 0 || MaximumTriangles < 0) throw new ArgumentOutOfRangeException(nameof(MaximumVertices));
        _ = new MeshResourceBudget(MaximumVertices, MaximumTriangles);
        if (IsoValue is { } iso && !double.IsFinite(iso)) throw new ArgumentOutOfRangeException(nameof(IsoValue));
    }
}

public static class BenchmarkScenarioCatalog
{
    private const int Small = 128;
    private const int Medium = 256;
    private static readonly (string Name, int Width, int Height, int Depth, Vector3D Spacing, Vector3D Origin, VolumeOrientation Orientation)[] Profiles =
    [
        ("small-isotropic", Small, Small, Small, new(1, 1, 1), new(0, 0, 0), VolumeOrientation.Identity),
        ("medium-anisotropic-rotated", Medium, Medium, Medium, new(0.7, 1.1, 2), new(37, -24, 18), new(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1))),
        ("large-anisotropic-rotated", 512, 512, 500, new(0.6, 0.9, 1.8), new(-120, 45, 80), new(new(1, 0, 0), new(0, 0, 1), new(0, -1, 0)))
    ];

    public static IReadOnlyList<BenchmarkScenario> Create()
    {
        var scenarios = new List<BenchmarkScenario>();
        foreach (var profile in Profiles)
        {
            Add(scenarios, Make(profile, BenchmarkWorkloadKind.DicomReconstruction, "dicom", "DicomVolumeReconstructor.Reconstruct"));

            foreach (var plane in new[] { "axial", "coronal", "sagittal" })
            foreach (var interpolation in new[] { "nearest", "trilinear" })
            foreach (var resolution in new[] { 256, 512, 1024 })
            {
                var planeSpacings = GetPlanePixelSpacings(profile, plane, resolution);
                var scenario = Make(profile, BenchmarkWorkloadKind.MprReconstruction,
                    $"mpr-{plane}-{interpolation}-{resolution}", $"MprReconstructor.{(interpolation == "nearest" ? "Nearest" : "Trilinear")}:{plane}",
                    interpolation, resolution, resolution, plane, planeSpacings.X, planeSpacings.Y);
                Add(scenarios, scenario);
            }

            foreach (var shape in new[] { "sphere", "cube", "cylinder", "complex" })
            foreach (var iso in shape == "complex" ? new[] { -40d, 0d, 40d } : new[] { -50d, 0d, 50d })
            {
                var scenario = Make(profile, BenchmarkWorkloadKind.Mc33Extraction,
                    $"mc33-{shape}-iso-{IsoId(iso)}", $"MarchingCubesExtractor.Extract:{shape}", isoValue: iso);
                Add(scenarios, scenario);
            }
        }
        return scenarios.AsReadOnly();
    }

    private static BenchmarkScenario Make((string Name, int Width, int Height, int Depth, Vector3D Spacing, Vector3D Origin, VolumeOrientation Orientation) profile,
        BenchmarkWorkloadKind workload, string label, string algorithm, string? interpolation = null, int outputWidth = 0, int outputHeight = 0,
        string? plane = null, double? planeSpacingX = null, double? planeSpacingY = null, double? isoValue = null)
    {
        int measuredIterations = workload switch
        {
            BenchmarkWorkloadKind.DicomReconstruction => profile.Width == 512 ? 5 : profile.Width == 256 ? 10 : 15,
            BenchmarkWorkloadKind.MprReconstruction => outputWidth == 1024 ? 5 : outputWidth == 512 ? 10 : 15,
            BenchmarkWorkloadKind.Mc33Extraction => profile.Width == 512 ? 5 : profile.Width == 256 ? 10 : 15,
            _ => 15
        };
        var scenario = new BenchmarkScenario(
            $"mopr.f7.{workload.ToString().ToLowerInvariant()}.{profile.Name}.{label.Replace(':', '.')}", workload, $"{profile.Name}/{label}",
            profile.Width, profile.Height, profile.Depth, profile.Spacing, profile.Origin,
            profile.Orientation.X, profile.Orientation.Y, profile.Orientation.Z,
            algorithm, interpolation, outputWidth, outputHeight, isoValue, 2, measuredIterations, 512L * 1024 * 1024,
            plane, planeSpacingX, planeSpacingY);
        scenario.Validate();
        return scenario;
    }

    private static (double X, double Y) GetPlanePixelSpacings(
        (string Name, int Width, int Height, int Depth, Vector3D Spacing, Vector3D Origin, VolumeOrientation Orientation) profile,
        string plane, int resolution)
    {
        double x = (profile.Width - 1) * profile.Spacing.X;
        double y = (profile.Height - 1) * profile.Spacing.Y;
        double z = (profile.Depth - 1) * profile.Spacing.Z;
        double Extent(Func<Vector3D, double> component) =>
            x * Math.Abs(component(profile.Orientation.X)) +
            y * Math.Abs(component(profile.Orientation.Y)) +
            z * Math.Abs(component(profile.Orientation.Z));
        double extentX = Extent(plane == "sagittal" ? axis => axis.Y : axis => axis.X);
        double extentY = Extent(plane == "axial" ? axis => axis.Y : axis => axis.Z);
        return (extentX / (resolution - 1), extentY / (resolution - 1));
    }

    private static void Add(List<BenchmarkScenario> scenarios, BenchmarkScenario scenario) => scenarios.Add(scenario);

    private static string IsoId(double value) => value.ToString("0", CultureInfo.InvariantCulture).Replace("-", "n", StringComparison.Ordinal).Replace("+", "p", StringComparison.Ordinal);
}
