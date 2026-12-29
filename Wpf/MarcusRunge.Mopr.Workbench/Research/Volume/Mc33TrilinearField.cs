namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Normalized trilinear scalar interpolant of one MC33 cell, relative to an isovalue.</summary>
internal readonly struct Mc33TrilinearField
{
    private readonly double a, b, c, d, e, f, g, h;

    internal Mc33TrilinearField(ReadOnlySpan<short> corners, double isoValue)
    {
        if (corners.Length != 8) throw new ArgumentException("Exactly eight cube corners are required.", nameof(corners));
        if (!double.IsFinite(isoValue)) throw new ArgumentOutOfRangeException(nameof(isoValue));

        Span<double> v = stackalloc double[8];
        double scale = 0;
        for (int n = 0; n < 8; n++)
        {
            v[n] = (double)corners[n] - isoValue;
            scale = Math.Max(scale, Math.Abs(v[n]));
        }
        if (scale > 0) for (int n = 0; n < 8; n++) v[n] /= scale;

        // Canonical MC33 corner order: 000, 100, 110, 010, 001, 101, 111, 011.
        a = v[0];
        b = v[1] - v[0];
        c = v[3] - v[0];
        d = v[4] - v[0];
        e = v[2] - v[1] - v[3] + v[0];
        f = v[5] - v[1] - v[4] + v[0];
        g = v[7] - v[3] - v[4] + v[0];
        h = v[6] - v[2] - v[5] - v[7] + v[1] + v[3] + v[4] - v[0];
    }

    internal double Evaluate(double x, double y, double z)
    {
        Validate(x, y, z);
        return a + b * x + c * y + d * z + e * x * y + f * x * z + g * y * z + h * x * y * z;
    }

    internal Vector3D Gradient(double x, double y, double z)
    {
        Validate(x, y, z);
        return new(b + e * y + f * z + h * y * z,
                   c + e * x + g * z + h * x * z,
                   d + f * x + g * y + h * x * y);
    }

    private static void Validate(double x, double y, double z)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z) ||
            x < 0 || x > 1 || y < 0 || y > 1 || z < 0 || z > 1)
            throw new ArgumentOutOfRangeException(nameof(x), "Local cube coordinates must be finite and within [0, 1].");
    }
}
