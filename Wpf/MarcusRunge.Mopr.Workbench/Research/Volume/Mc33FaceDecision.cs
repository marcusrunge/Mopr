namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Shared-face asymptotic decision for a bilinear, sign-alternating cube face.</summary>
internal static class Mc33FaceDecision
{
    /// <summary>Returns true when the two above-isovalue corners connect across the face.</summary>
    /// <remarks>Values are ordered cyclically as (0,0), (1,0), (1,1), (0,1).
    /// Equal-to-isovalue samples are classified as outside by the caller's strict greater-than convention.</remarks>
    internal static bool ConnectPositiveCorners(ReadOnlySpan<short> values, double isoValue)
    {
        if (values.Length != 4) throw new ArgumentException("Exactly four cyclic face values are required.", nameof(values));
        if (!double.IsFinite(isoValue)) throw new ArgumentOutOfRangeException(nameof(isoValue));

        Span<double> relative = stackalloc double[4];
        double scale = 0;
        for (int i = 0; i < 4; i++)
        {
            relative[i] = values[i] - isoValue;
            scale = Math.Max(scale, Math.Abs(relative[i]));
        }

        // The decider is defined only for alternating signs on the four corners.
        bool p0 = relative[0] > 0, p1 = relative[1] > 0, p2 = relative[2] > 0, p3 = relative[3] > 0;
        if (p0 != p2 || p1 != p3 || p0 == p1)
            throw new ArgumentException("Face values must alternate strictly across the isovalue.", nameof(values));

        // Normalization avoids overflow in the determinant for extreme finite isovalues.
        for (int i = 0; i < 4; i++) relative[i] /= scale;
        double determinant = relative[0] * relative[2] - relative[1] * relative[3];
        if (determinant == 0) return true;
        return p0 ? determinant > 0 : determinant < 0;
    }
}
