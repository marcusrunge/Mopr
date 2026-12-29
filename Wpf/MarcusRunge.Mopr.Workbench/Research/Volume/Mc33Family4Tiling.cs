namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Reference-verified family-4 tilings for uniform values within each sign group.</summary>
/// <remarks>Nonuniform magnitudes require the complete trilinear interior test and are rejected.</remarks>
internal static class Mc33Family4Tiling
{
    internal static bool TrySelect(ReadOnlySpan<short> corners, double isoValue, out int[] edges)
    {
        int mask = Mc33CaseTable.Classify(corners, isoValue);
        var (family, configuration) = Mc33CaseTable.Get(mask);
        if (family != 4) throw new ArgumentException("The cube does not belong to MC33 family 4.", nameof(corners));

        short positive = 0, negative = 0;
        bool hasPositive = false, hasNegative = false;
        for (int i = 0; i < 8; i++)
        {
            if (corners[i] > isoValue)
            {
                if (hasPositive && corners[i] != positive) { edges = []; return false; }
                positive = corners[i]; hasPositive = true;
            }
            else
            {
                if (hasNegative && corners[i] != negative) { edges = []; return false; }
                negative = corners[i]; hasNegative = true;
            }
        }

        // The signed TEST4 entry selects the polarity of the interior connectivity test.
        // This branch is restricted to the analytically symmetric two-level subfamily.
        double positiveDistance = (double)positive - isoValue;
        double negativeDistance = isoValue - negative;
        if (positiveDistance == negativeDistance) { edges = []; return false; }
        int sign = Mc33LookupTables.Get("TEST4").At(configuration);
        bool useSixTriangles = sign > 0 ? positiveDistance > negativeDistance : positiveDistance < negativeDistance;
        var table = Mc33LookupTables.Get(useSixTriangles ? "TILING4_2" : "TILING4_1");
        edges = new int[table.Shape[1]];
        for (int i = 0; i < edges.Length; i++)
        {
            int edge = table.At(configuration, i);
            var (a, b) = Mc33CellTopology.Edge(edge);
            if (((mask >> a) & 1) == ((mask >> b) & 1)) throw new InvalidOperationException("MC33 family-4 tiling references a non-crossing edge.");
            edges[i] = edge;
        }
        return true;
    }
}
