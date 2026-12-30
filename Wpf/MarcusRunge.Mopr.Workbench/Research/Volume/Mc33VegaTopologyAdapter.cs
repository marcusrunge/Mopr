namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Converts Vega MC33 cube numbering to the existing MOPR/Lewiner cube numbering.</summary>
internal static class Mc33VegaTopologyAdapter
{
    // Vega corners are ordered around x-min and x-max faces, unlike MOPR's z-min/z-max faces.
    private static readonly int[] VegaToMoprCorners = [0, 3, 7, 4, 1, 2, 6, 5];
    private static readonly int[] VegaToMoprEdges = [3, 11, 7, 8, 1, 10, 5, 9, 0, 2, 6, 4];

    internal static int Corner(int vegaCorner)
    {
        if ((uint)vegaCorner >= 8) throw new ArgumentOutOfRangeException(nameof(vegaCorner));
        return VegaToMoprCorners[vegaCorner];
    }

    internal static int Edge(int vegaEdge)
    {
        if ((uint)vegaEdge > 12) throw new ArgumentOutOfRangeException(nameof(vegaEdge));
        return vegaEdge == 12 ? 12 : VegaToMoprEdges[vegaEdge];
    }

    internal static void ToVegaSignedValues(ReadOnlySpan<short> moprCorners, double isoValue, Span<double> destination)
    {
        if (moprCorners.Length != 8) throw new ArgumentException("Eight MOPR corner values are required.", nameof(moprCorners));
        if (destination.Length < 8) throw new ArgumentException("Eight destination slots are required.", nameof(destination));
        if (!double.IsFinite(isoValue)) throw new ArgumentOutOfRangeException(nameof(isoValue));
        for (int i = 0; i < 8; i++) destination[i] = isoValue - moprCorners[VegaToMoprCorners[i]];
    }

    internal static int[] SelectMoprEdges(ReadOnlySpan<short> moprCorners, double isoValue)
    {
        Span<double> signedValues = stackalloc double[8];
        ToVegaSignedValues(moprCorners, isoValue, signedValues);
        int[] vegaEdges = Mc33VegaCaseSelector.Select(signedValues);
        for (int i = 0; i < vegaEdges.Length; i++) vegaEdges[i] = Edge(vegaEdges[i]);
        return vegaEdges;
    }
}
