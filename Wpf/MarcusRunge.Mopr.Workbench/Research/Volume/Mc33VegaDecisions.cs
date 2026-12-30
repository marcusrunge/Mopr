namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Face and corrected interior decisions ported from Vega MC33 C library 5.5.</summary>
/// <remarks>Corner order is Vega's 0,1,2,3 on the x-min face and 4,5,6,7 on the x-max face. Inputs are signed differences (isoValue - scalarValue).</remarks>
internal static class Mc33VegaDecisions
{
    internal static int FaceTest(int face, ReadOnlySpan<double> v)
    {
        Validate(v);
        return face switch
        {
            0 => v[0] * v[5] < v[1] * v[4] ? 0x48 : 0x84,
            1 => v[1] * v[6] < v[2] * v[5] ? 0x24 : 0x42,
            2 => v[3] * v[6] < v[2] * v[7] ? 0x21 : 0x12,
            3 => v[0] * v[7] < v[3] * v[4] ? 0x18 : 0x81,
            4 => v[0] * v[2] < v[1] * v[3] ? 0x50 : 0xA0,
            5 => v[4] * v[6] < v[5] * v[7] ? 0x05 : 0x0A,
            _ => throw new ArgumentOutOfRangeException(nameof(face))
        };
    }

    internal static int FaceTests(int mask, ReadOnlySpan<double> v, Span<int> results)
    {
        Validate(v);
        ArgumentOutOfRangeException.ThrowIfNegative(mask);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(mask, 255);
        if (results.Length < 6) throw new ArgumentException("Six result slots are required.", nameof(results));

        // The face mask determines whether the alternating sign pattern is present.
        results[0] = (mask & 0xCC) switch { 0x84 => v[0] * v[5] < v[1] * v[4] ? -1 : 1, 0x48 => v[0] * v[5] < v[1] * v[4] ? 1 : -1, _ => 0 };
        results[1] = (mask & 0x66) switch { 0x42 => v[1] * v[6] < v[2] * v[5] ? -1 : 1, 0x24 => v[1] * v[6] < v[2] * v[5] ? 1 : -1, _ => 0 };
        results[2] = (mask & 0x33) switch { 0x12 => v[3] * v[6] < v[2] * v[7] ? -1 : 1, 0x21 => v[3] * v[6] < v[2] * v[7] ? 1 : -1, _ => 0 };
        results[3] = (mask & 0x99) switch { 0x81 => v[0] * v[7] < v[3] * v[4] ? -1 : 1, 0x18 => v[0] * v[7] < v[3] * v[4] ? 1 : -1, _ => 0 };
        results[4] = (mask & 0xF0) switch { 0xA0 => v[0] * v[2] < v[1] * v[3] ? -1 : 1, 0x50 => v[0] * v[2] < v[1] * v[3] ? 1 : -1, _ => 0 };
        results[5] = (mask & 0x0F) switch { 0x0A => v[4] * v[6] < v[5] * v[7] ? -1 : 1, 0x05 => v[4] * v[6] < v[5] * v[7] ? 1 : -1, _ => 0 };
        return results[0] + results[1] + results[2] + results[3] + results[4] + results[5];
    }

    internal static int InteriorTest(int diagonal, bool case13, ReadOnlySpan<double> v)
    {
        Validate(v);
        ArgumentOutOfRangeException.ThrowIfNegative(diagonal);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(diagonal, 3);
        double at = v[4] - v[0], bt = v[5] - v[1], ct = v[6] - v[2], dt = v[7] - v[3];
        double a = at * ct - bt * dt;

        // Preserve the reference's strict sign and zero decisions before dividing.
        if (a < 0 ? (diagonal & 1) != 0 : (diagonal & 1) == 0 || a == 0) return 0;
        double t = 0.5 * (v[3] * bt - v[2] * at + v[1] * dt - v[0] * ct) / a;
        if (t <= 0 || t >= 1) return 0;
        at = v[0] + at * t;
        bt = v[1] + bt * t;
        ct = v[2] + ct * t;
        dt = v[3] + dt * t;
        double ac = at * ct, bd = bt * dt;
        if ((diagonal & 1) != 0)
        {
            if (ac < bd && bd >= 0) return (IsNegative(bt) == IsNegative(v[diagonal]) ? 1 : 0) + (case13 ? 1 : 0);
        }
        else if (ac > bd && ac >= 0)
            return (IsNegative(at) == IsNegative(v[diagonal]) ? 1 : 0) + (case13 ? 1 : 0);
        return 0;
    }

    private static bool IsNegative(double value) => BitConverter.DoubleToInt64Bits(value) < 0;

    private static void Validate(ReadOnlySpan<double> values)
    {
        if (values.Length != 8) throw new ArgumentException("Exactly eight Vega-ordered corner values are required.", nameof(values));
        foreach (double value in values)
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(values), "Corner values must be finite.");
    }
}
