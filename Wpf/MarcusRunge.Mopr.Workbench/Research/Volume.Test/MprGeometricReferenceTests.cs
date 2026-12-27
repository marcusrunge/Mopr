using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class MprGeometricReferenceTests
{
    private static readonly Vector3D PatientCentre = new(39, -11, 102);

    private static ScalarVolume CreateRotatedGradient()
    {
        // The voxel X axis points posterior, voxel Y points patient right, and voxel Z points superior.
        var orientation = new VolumeOrientation(new(0, 1, 0), new(-1, 0, 0), new(0, 0, 1));
        var geometry = new VolumeGeometry(new(40, -12, 100), new(0.5, 0.5, 1), orientation);
        var volume = new ScalarVolume(5, 5, 5, geometry);
        for (int z = 0; z < volume.Depth; z++)
            for (int y = 0; y < volume.Height; y++)
                for (int x = 0; x < volume.Width; x++) volume[x, y, z] = (short)(10 * x + 20 * y + 40 * z);
        return volume;
    }

    private static double AnalyticalIntensity(Vector3D patient)
    {
        // This inverse is derived analytically from the known fixture, not from VolumeGeometry.ToVoxel.
        double x = (patient.Y + 12) / 0.5;
        double y = (40 - patient.X) / 0.5;
        double z = patient.Z - 100;
        return 10 * x + 20 * y + 40 * z;
    }

    [Fact]
    public void RotatedAxialPlaneRemainsAtConstantPatientZ()
    {
        var plane = MprStandardPlanes.Axial(PatientCentre, 0.5, 0.5, 3, 3);
        AssertPlaneMatchesAnalyticalGradient(plane, p => p.Z, PatientCentre.Z);
        Assert.Equal(new Vector3D(0, 0, 1), plane.Normal);
    }

    [Fact]
    public void RotatedCoronalPlaneRemainsAtConstantPatientY()
    {
        var plane = MprStandardPlanes.Coronal(PatientCentre, 0.5, 1, 3, 3);
        AssertPlaneMatchesAnalyticalGradient(plane, p => p.Y, PatientCentre.Y);
        Assert.Equal(new Vector3D(0, 1, 0), plane.Normal);
    }

    [Fact]
    public void RotatedSagittalPlaneRemainsAtConstantPatientX()
    {
        var plane = MprStandardPlanes.Sagittal(PatientCentre, 0.5, 1, 3, 3);
        AssertPlaneMatchesAnalyticalGradient(plane, p => p.X, PatientCentre.X);
        Assert.Equal(new Vector3D(-1, 0, 0), plane.Normal);
    }

    [Fact]
    public void TrilinearReproducesAnalyticalGradientAtFractionalVoxelCentres()
    {
        var volume = CreateRotatedGradient();
        var point = new Vector3D(39.125, -10.875, 102.25);
        Assert.Equal(AnalyticalIntensity(point), VolumeSampler.TrilinearPatient(volume, point), 8);
        var plane = MprStandardPlanes.Axial(point, 0.125, 0.125, 3, 3);
        var image = MprReconstructor.Trilinear(volume, plane, -200, TestContext.Current.CancellationToken);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++) Assert.Equal(AnalyticalIntensity(plane.PatientPosition(x, y)), image[x, y], 8);
    }

    [Fact]
    public void OutsideRotatedVolumeUsesBackgroundInsteadOfEdgeReplication()
    {
        var volume = CreateRotatedGradient();
        var outside = new Vector3D(40.01, -11, 102);
        Assert.Equal(-999, VolumeSampler.TrilinearPatient(volume, outside, -999));
        Assert.Equal(-999, VolumeSampler.NearestPatient(volume, outside, -999));
        Assert.Equal(140, VolumeSampler.TrilinearPatient(volume, PatientCentre));
    }

    private static void AssertPlaneMatchesAnalyticalGradient(MprPlane plane, Func<Vector3D, double> constantAxis, double expectedCoordinate)
    {
        var volume = CreateRotatedGradient();
        var image = MprReconstructor.Trilinear(volume, plane, -999, TestContext.Current.CancellationToken);
        for (int y = 0; y < plane.Height; y++)
        {
            for (int x = 0; x < plane.Width; x++)
            {
                var patient = plane.PatientPosition(x, y);
                Assert.Equal(expectedCoordinate, constantAxis(patient), 8);
                Assert.Equal(AnalyticalIntensity(patient), image[x, y], 8);
            }
        }
    }
}
