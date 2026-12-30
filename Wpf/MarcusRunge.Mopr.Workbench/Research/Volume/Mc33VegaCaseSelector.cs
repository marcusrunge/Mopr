namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Selects corrected Vega MC33 triangle patterns for all cube configurations.</summary>
/// <remarks>Uses Vega corner ordering and signed differences (isovalue minus scalar value). Returned values 0..11 are Vega edge indices; 12 denotes a cell interior vertex.</remarks>
internal static class Mc33VegaCaseSelector
{
    internal static int[] Select(ReadOnlySpan<double> values)
    {
        if (values.Length != 8) throw new ArgumentException("Exactly eight Vega-ordered corner values are required.", nameof(values));
        int mask = 0;
        for (int corner = 0; corner < 8; corner++)
        {
            if (!double.IsFinite(values[corner])) throw new ArgumentOutOfRangeException(nameof(values));
            if (BitConverter.DoubleToInt64Bits(values[corner]) < 0) mask |= 1 << (7 - corner);
        }
        if (mask is 0 or 255) return [];

        ushort descriptor = Mc33VegaLookupTable.Get((mask & 0x80) != 0 ? mask ^ 255 : mask);
        bool m = (mask & 0x80) != 0 ? (descriptor & 0x800) == 0 : (descriptor & 0x800) != 0;
        int k = descriptor & 0x7FF;
        int faceMask = m ? mask : mask ^ 255;
        Span<int> faces = stackalloc int[6];
        int offset;
        switch (descriptor >> 12)
        {
            case 0: offset = k; break;
            case 1: offset = (faceMask & Mc33VegaDecisions.FaceTest(k >> 2, values)) != 0 ? 183 + 2 * k : 159 + k; break;
            case 2: offset = Interior(k, values) ? 239 + 6 * k : 231 + 2 * k; break;
            case 3:
                offset = (faceMask & Mc33VegaDecisions.FaceTest(k % 6, values)) != 0 ? 575 + 5 * k : Interior(k / 6, values) ? 407 + 7 * k : 335 + 3 * k;
                break;
            case 4:
                offset = Mc33VegaDecisions.FaceTests(faceMask, values, faces) switch
                {
                    -3 => 695 + 3 * k,
                    -1 => (faces[4] + faces[5] < 0 ? (faces[0] + faces[2] < 0 ? 759 : 799) : 719) + 5 * k,
                    1 => (faces[4] + faces[5] < 0 ? 983 : (faces[0] + faces[2] < 0 ? 839 : 911)) + 9 * k,
                    _ => Interior(k >> 1, values) ? 1095 + 9 * k : 1055 + 5 * k
                };
                break;
            case 5:
                int sum10 = Mc33VegaDecisions.FaceTests(faceMask, values, faces);
                if (sum10 == -2)
                    offset = (Interior(0, values) || (k != 2 && Interior(k != 0 ? 1 : 3, values))) ? 1213 + (k << 3) : 1189 + (k << 2);
                else if (sum10 == 0)
                    offset = (faces[2 + k] < 0 ? 1261 : 1285) + (k << 3);
                else
                    offset = (Interior(k == 2 ? 1 : 2, values) || (k != 2 && Interior(k != 0 ? 3 : 1, values))) ? 1237 + (k << 3) : 1201 + (k << 2);
                break;
            case 6:
                int sum12 = Mc33VegaDecisions.FaceTests(faceMask, values, faces);
                offset = sum12 switch
                {
                    -2 => Interior((0xDA010C >> (k << 1)) & 3, values) ? 1453 + (k << 3) : 1357 + (k << 2),
                    0 => (faces[k >> 1] < 0 ? 1645 : 1741) + (k << 3),
                    _ => Interior((0xA7B7E5 >> (k << 1)) & 3, values) ? 1549 + (k << 3) : 1405 + (k << 2)
                };
                break;
            case 7:
                int sum13 = Math.Abs(Mc33VegaDecisions.FaceTests(165, values, faces));
                if (sum13 == 0)
                {
                    k = (faces[1] < 0 ? 2 : 0) | (faces[5] < 0 ? 1 : 0);
                    if (faces[0] * faces[1] == faces[5]) offset = 2157 + 12 * k;
                    else
                    {
                        int c = Mc33VegaDecisions.InteriorTest(k, true, values);
                        offset = 2285 + (c != 0 ? 10 * k - 40 * c : 6 * k);
                    }
                }
                else if (sum13 == 2)
                {
                    offset = 1917 + 10 * ((faces[0] < 0 ? (faces[2] > 0 ? 1 : 0) : 12 + (faces[2] < 0 ? 1 : 0)) + (faces[1] < 0 ? (faces[3] < 0 ? 1 : 0) : 6 + (faces[3] > 0 ? 1 : 0)));
                    if (faces[4] > 0) offset += 30;
                }
                else if (sum13 == 4)
                {
                    k = 21 + 11 * faces[0] + 4 * faces[1] + 3 * faces[2] + 2 * faces[3] + faces[4];
                    if ((k >> 4) != 0) k -= (k & 32) != 0 ? 20 : 10;
                    offset = 1845 + 3 * k;
                }
                else offset = 1839 + 2 * faces[0];
                break;
            default: throw new InvalidOperationException("Invalid Vega MC33 case descriptor.");
        }

        // Every triangle pattern terminates when the leading nibble is zero.
        var edges = new List<int>(36);
        for (int i = offset + 1; i < Mc33VegaLookupTable.EntryCount; i++)
        {
            ushort triangle = Mc33VegaLookupTable.Get(i);
            for (int j = 0; j < 3; j++)
            {
                int edge = (triangle >> (4 * j)) & 0xF;
                if (edge > 12) throw new InvalidOperationException("Invalid Vega MC33 edge index.");
                edges.Add(edge);
            }
            // Complementary cases require the opposite winding for shared faces.
            if (!m)
            {
                int last = edges.Count - 1;
                (edges[last - 1], edges[last]) = (edges[last], edges[last - 1]);
            }
            if ((triangle & 0xF000) == 0) return [.. edges];
        }
        throw new InvalidOperationException("Unterminated Vega MC33 triangle pattern.");
    }

    private static bool Interior(int diagonal, ReadOnlySpan<double> values) => Mc33VegaDecisions.InteriorTest(diagonal, false, values) != 0;
}
