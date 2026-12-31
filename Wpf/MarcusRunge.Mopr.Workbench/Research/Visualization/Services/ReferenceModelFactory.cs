using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Services;

public sealed record ReferenceMesh(string Key, TriangleMesh Mesh);

/// <summary>Builds only small deterministic synthetic reference volumes through the existing research APIs.</summary>
public sealed class ReferenceModelFactory
{
    public const string Sphere = "sphere";
    public const string Cube = "cube";
    public const string Cylinder = "cylinder";
    public const string Asymmetric = "asymmetric";

    private const short Inside = 100;
    private const short Outside = -100;
    private const double IsoValue = 0;

    public Task<ReferenceMesh> CreateAsync(string key, CancellationToken cancellationToken = default)
        => Task.Run(() => Create(key, cancellationToken), cancellationToken);

    private static ReferenceMesh Create(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var volume = key == Asymmetric ? CreateAsymmetricVolume() : CreateReferenceVolume();
        Vector3D centre = key == Asymmetric
            ? volume.Geometry.ToPatient(new((volume.Width - 1) / 2.0, (volume.Height - 1) / 2.0, (volume.Depth - 1) / 2.0))
            : new(0, 0, 0);

        switch (key)
        {
            case Sphere:
                SyntheticVolumes.Sphere(volume, centre, 15, Inside, Outside);
                break;
            case Cube:
                SyntheticVolumes.Cube(volume, centre, 28, Inside, Outside);
                break;
            case Cylinder:
                SyntheticVolumes.Cylinder(volume, centre, 11, 34, new(0, 0, 1), Inside, Outside);
                break;
            case Asymmetric:
                SyntheticVolumes.Cylinder(volume, centre, 10, 32, new(1, 2, 3), Inside, Outside);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown synthetic reference model.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var mesh = MarchingCubesExtractor.Extract(volume, IsoValue, cancellationToken: cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new ReferenceMesh(key, mesh);
    }

    private static ScalarVolume CreateReferenceVolume()
    {
        const int size = 48;
        return new ScalarVolume(size, size, size,
            new VolumeGeometry(new(-23.5, -23.5, -23.5), new(1, 1, 1), VolumeOrientation.Identity));
    }

    private static ScalarVolume CreateAsymmetricVolume()
    {
        var orientation = new VolumeOrientation(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1));
        var geometry = new VolumeGeometry(new(120, -85, 42), new(0.8, 1.1, 1.5), orientation);
        return new ScalarVolume(44, 40, 38, geometry);
    }
}
