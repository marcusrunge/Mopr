namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Three-dimensional coordinates in millimetres (LPS) or dimensionless direction components.</summary>
public readonly record struct Vector3D(double X, double Y, double Z)
{
    public static Vector3D operator +(Vector3D a, Vector3D b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vector3D operator -(Vector3D a, Vector3D b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vector3D operator *(double s, Vector3D a) => new(s * a.X, s * a.Y, s * a.Z);
    public static Vector3D operator *(Vector3D a, double s) => s * a;
    public double Dot(Vector3D b) => X * b.X + Y * b.Y + Z * b.Z;
    public Vector3D Cross(Vector3D b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    public double Length => Math.Sqrt(Dot(this));
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);
    public Vector3D Unit()
    {
        if (!IsFinite || !double.IsFinite(Length) || Length <= 0) throw new ArgumentException("Direction must be finite and nonzero.");
        return (1.0 / Length) * this;
    }
}

/// <summary>Validated right-handed orthonormal basis, with columns X, Y and Z.</summary>
public sealed class VolumeOrientation
{
    public static VolumeOrientation Identity { get; } = new(new(1, 0, 0), new(0, 1, 0), new(0, 0, 1));
    public Vector3D X { get; }
    public Vector3D Y { get; }
    public Vector3D Z { get; }
    public VolumeOrientation(Vector3D x, Vector3D y, Vector3D z)
    {
        const double tolerance = 1e-8;
        if (!x.IsFinite || !y.IsFinite || !z.IsFinite || Math.Abs(x.Length - 1) > tolerance || Math.Abs(y.Length - 1) > tolerance || Math.Abs(z.Length - 1) > tolerance || Math.Abs(x.Dot(y)) > tolerance || Math.Abs(x.Dot(z)) > tolerance || Math.Abs(y.Dot(z)) > tolerance || Math.Abs(x.Cross(y).Dot(z) - 1) > tolerance)
            throw new ArgumentException("Orientation must be finite, unit length, orthogonal and right-handed.");
        X = x; Y = y; Z = z;
    }
}

/// <summary>Affine transform between voxel centres and DICOM LPS patient millimetres.</summary>
public sealed class VolumeGeometry
{
    public Vector3D Origin { get; }
    public Vector3D Spacing { get; }
    public VolumeOrientation Orientation { get; }
    public VolumeGeometry(Vector3D origin, Vector3D spacing, VolumeOrientation orientation)
    {
        if (!origin.IsFinite) throw new ArgumentException("Origin must be finite.", nameof(origin));
        if (!spacing.IsFinite || spacing.X <= 0 || spacing.Y <= 0 || spacing.Z <= 0) throw new ArgumentException("Spacing must be finite and positive.", nameof(spacing));
        Orientation = orientation ?? throw new ArgumentNullException(nameof(orientation));
        Origin = origin; Spacing = spacing;
    }
    public Vector3D ToPatient(Vector3D voxel)
    {
        if (!voxel.IsFinite) throw new ArgumentException("Voxel coordinates must be finite.", nameof(voxel));
        var p = Origin + voxel.X * Spacing.X * Orientation.X + voxel.Y * Spacing.Y * Orientation.Y + voxel.Z * Spacing.Z * Orientation.Z;
        if (!p.IsFinite) throw new OverflowException("Patient coordinate transform overflowed.");
        return p;
    }
    public Vector3D ToVoxel(Vector3D patient)
    {
        if (!patient.IsFinite) throw new ArgumentException("Patient coordinates must be finite.", nameof(patient));
        // The inverse of an orthonormal basis is its transpose.
        var delta = patient - Origin;
        var voxel = new Vector3D(delta.Dot(Orientation.X) / Spacing.X, delta.Dot(Orientation.Y) / Spacing.Y, delta.Dot(Orientation.Z) / Spacing.Z);
        if (!voxel.IsFinite) throw new OverflowException("Voxel coordinate transform overflowed.");
        return voxel;
    }
}
