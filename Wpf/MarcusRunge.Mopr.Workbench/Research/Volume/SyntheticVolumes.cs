namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Deterministic, centre-sampled physical test objects in LPS patient space.</summary>
public static class SyntheticVolumes
{
    private static void Fill(ScalarVolume volume, short inside, short outside, Func<Vector3D, bool> contains)
    {
        ArgumentNullException.ThrowIfNull(volume);
        for (int k = 0; k < volume.Depth; k++)
            for (int j = 0; j < volume.Height; j++)
                for (int i = 0; i < volume.Width; i++) volume[i, j, k] = contains(volume.PatientPosition(i, j, k)) ? inside : outside;
    }
    private static void Validate(Vector3D centre, double radius)
    {
        if (!centre.IsFinite) throw new ArgumentException("Shape centre must be finite.", nameof(centre));
        if (!double.IsFinite(radius) || radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius), "Shape size must be finite and positive.");
    }
    public static void Cube(ScalarVolume volume, Vector3D centre, double side, short inside, short outside)
    {
        Validate(centre, side);
        double half = side / 2;
        Fill(volume, inside, outside, p => Math.Abs(p.X - centre.X) <= half && Math.Abs(p.Y - centre.Y) <= half && Math.Abs(p.Z - centre.Z) <= half);
    }
    public static void Sphere(ScalarVolume volume, Vector3D centre, double radius, short inside, short outside)
    {
        Validate(centre, radius);
        Fill(volume, inside, outside, p => { var d = p - centre; return d.Length <= radius; });
    }
    public static void Cylinder(ScalarVolume volume, Vector3D centre, double radius, double height, Vector3D axis, short inside, short outside)
    {
        Validate(centre, radius);
        if (!double.IsFinite(height) || height <= 0) throw new ArgumentOutOfRangeException(nameof(height), "Cylinder height must be finite and positive.");
        var unit = axis.Unit();
        Fill(volume, inside, outside, p => { var d = p - centre; double axial = d.Dot(unit); return Math.Abs(axial) <= height / 2 && (d - axial * unit).Length <= radius; });
    }
}
