namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Samples scalar intensities at continuous voxel or DICOM LPS patient coordinates.</summary>
public static class VolumeSampler
{
    public static double NearestPatient(ScalarVolume volume, Vector3D patient, double background = 0)
    {
        ArgumentNullException.ThrowIfNull(volume);
        return Nearest(volume, volume.Geometry.ToVoxel(patient), background);
    }

    public static double TrilinearPatient(ScalarVolume volume, Vector3D patient, double background = 0)
    {
        ArgumentNullException.ThrowIfNull(volume);
        return Trilinear(volume, volume.Geometry.ToVoxel(patient), background);
    }

    public static double Nearest(ScalarVolume volume, Vector3D voxel, double background = 0)
    {
        ArgumentNullException.ThrowIfNull(volume);
        ValidateBackground(background);
        if (!Inside(volume, voxel)) return background;

        // Reject positions outside the centre domain before rounding, preventing accidental edge replication.
        int x = (int)Math.Round(voxel.X, MidpointRounding.AwayFromZero);
        int y = (int)Math.Round(voxel.Y, MidpointRounding.AwayFromZero);
        int z = (int)Math.Round(voxel.Z, MidpointRounding.AwayFromZero);
        return volume[x, y, z];
    }

    public static double Trilinear(ScalarVolume volume, Vector3D voxel, double background = 0)
    {
        ArgumentNullException.ThrowIfNull(volume);
        ValidateBackground(background);
        if (!Inside(volume, voxel)) return background;

        int x0 = (int)Math.Floor(voxel.X), y0 = (int)Math.Floor(voxel.Y), z0 = (int)Math.Floor(voxel.Z);
        // The last voxel centre is valid; only its existing neighbour is needed at that boundary.
        int x1 = Math.Min(x0 + 1, volume.Width - 1);
        int y1 = Math.Min(y0 + 1, volume.Height - 1);
        int z1 = Math.Min(z0 + 1, volume.Depth - 1);
        double tx = voxel.X - x0, ty = voxel.Y - y0, tz = voxel.Z - z0;

        double c00 = Lerp(volume[x0, y0, z0], volume[x1, y0, z0], tx);
        double c10 = Lerp(volume[x0, y1, z0], volume[x1, y1, z0], tx);
        double c01 = Lerp(volume[x0, y0, z1], volume[x1, y0, z1], tx);
        double c11 = Lerp(volume[x0, y1, z1], volume[x1, y1, z1], tx);
        return Lerp(Lerp(c00, c10, ty), Lerp(c01, c11, ty), tz);
    }

    private static bool Inside(ScalarVolume volume, Vector3D voxel) => voxel.IsFinite &&
        voxel.X >= 0 && voxel.X <= volume.Width - 1d &&
        voxel.Y >= 0 && voxel.Y <= volume.Height - 1d &&
        voxel.Z >= 0 && voxel.Z <= volume.Depth - 1d;

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static void ValidateBackground(double background)
    {
        if (!double.IsFinite(background)) throw new ArgumentOutOfRangeException(nameof(background), "Background intensity must be finite.");
    }
}
