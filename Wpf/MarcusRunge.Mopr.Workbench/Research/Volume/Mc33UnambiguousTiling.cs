namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Selects MC33 triangles for case families that require no face or interior ambiguity tests.</summary>
internal static class Mc33UnambiguousTiling
{
    internal static bool TryGet(int mask, out int[] edges)
    {
        var (family, configuration) = Mc33CaseTable.Get(mask);
        if (family == 0)
        {
            edges = [];
            return true;
        }

        // These families have exactly one tiling per configuration; ambiguous families are never approximated.
        if (family is not (1 or 2 or 5 or 8 or 9 or 11 or 14))
        {
            edges = [];
            return false;
        }

        var table = Mc33LookupTables.Get($"TILING{family}");
        int length = table.Shape[1];
        edges = new int[length];
        for (int n = 0; n < length; n++)
        {
            int edge = table.At(configuration, n);
            if ((uint)edge >= 12) throw new InvalidOperationException("Unexpected MC33 edge in an unambiguous tiling.");
            var (a, b) = Mc33CellTopology.Edge(edge);
            if (((mask >> a) & 1) == ((mask >> b) & 1))
                throw new InvalidOperationException("MC33 tiling references a non-crossing cube edge.");
            edges[n] = edge;
        }
        if (length % 3 != 0) throw new InvalidOperationException("MC33 tiling does not contain complete triangles.");
        return true;
    }
}
