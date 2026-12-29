namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Resolves the single ambiguous face in MC33 family 3 using the bilinear asymptotic decider.</summary>
internal static class Mc33Family3Tiling
{
    // Lewiner TEST3 face identifiers map to the canonical faces in Mc33CellTopology.
    private static readonly int[] FaceByTestId = [2, 5, 3, 4, 0, 1];

    internal static int[] Select(ReadOnlySpan<short> corners, double isoValue)
    {
        int mask = Mc33CaseTable.Classify(corners, isoValue);
        var (family, configuration) = Mc33CaseTable.Get(mask);
        if (family != 3) throw new ArgumentException("The cube does not belong to MC33 family 3.", nameof(corners));

        int test = Mc33LookupTables.Get("TEST3").At(configuration);
        int face = FaceByTestId[Math.Abs(test) - 1];
        Span<short> faceValues = stackalloc short[4];
        for (int n = 0; n < 4; n++) faceValues[n] = corners[Mc33CellTopology.FaceCorner(face, n)];

        // The connected-positive topology uses four triangles; the separated topology uses two.
        bool connectPositive = Mc33FaceDecision.ConnectPositiveCorners(faceValues, isoValue);
        // Negative TEST3 entries invert the reference topology decision.
        if (test < 0) connectPositive = !connectPositive;
        var table = Mc33LookupTables.Get(connectPositive ? "TILING3_2" : "TILING3_1");
        int[] edges = new int[table.Shape[1]];
        for (int n = 0; n < edges.Length; n++)
        {
            int edge = table.At(configuration, n);
            var (a, b) = Mc33CellTopology.Edge(edge);
            if (((mask >> a) & 1) == ((mask >> b) & 1)) throw new InvalidOperationException("MC33 family 3 references a non-crossing edge.");
            edges[n] = edge;
        }
        return edges;
    }
}
