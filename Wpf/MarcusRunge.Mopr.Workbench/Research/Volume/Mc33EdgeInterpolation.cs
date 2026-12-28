namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Physically accurate MC33 cube-edge intersection with deterministic endpoint handling.</summary>
internal static class Mc33EdgeInterpolation
{
    internal static Vector3D Interpolate(ScalarVolume volume, int i, int j, int k, int edge, double isoValue)
    {
        ArgumentNullException.ThrowIfNull(volume);
        if (!double.IsFinite(isoValue)) throw new ArgumentOutOfRangeException(nameof(isoValue));
        var (a, b) = Mc33CellTopology.Edge(edge);
        var ca = Mc33CellTopology.Corner(a); var cb = Mc33CellTopology.Corner(b);
        int ax = checked(i + ca.X), ay = checked(j + ca.Y), az = checked(k + ca.Z);
        int bx = checked(i + cb.X), by = checked(j + cb.Y), bz = checked(k + cb.Z);
        short va = volume[ax, ay, az], vb = volume[bx, by, bz];
        bool insideA = va > isoValue, insideB = vb > isoValue;
        if (insideA == insideB) throw new ArgumentException("The requested edge does not cross the isovalue.", nameof(edge));

        // Scale the differences before division to avoid overflow with extreme finite isovalues.
        double da = (double)va - isoValue, db = (double)vb - isoValue;
        double scale = Math.Max(Math.Abs(da), Math.Abs(db));
        double aScaled = da / scale, bScaled = db / scale;
        double denominator = aScaled - bScaled;
        if (!double.IsFinite(denominator) || denominator == 0) throw new InvalidOperationException("Invalid edge interpolation denominator.");
        double t = Math.Clamp(aScaled / denominator, 0, 1);
        var voxel = new Vector3D(ax + t * (bx - ax), ay + t * (by - ay), az + t * (bz - az));
        return volume.Geometry.ToPatient(voxel);
    }
}
