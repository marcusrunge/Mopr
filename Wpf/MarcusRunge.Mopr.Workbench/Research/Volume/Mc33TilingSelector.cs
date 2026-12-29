namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Central MC33 tiling dispatcher; unsupported ambiguity families fail closed.</summary>
internal static class Mc33TilingSelector
{
    internal static bool TrySelect(ReadOnlySpan<short> corners, double isoValue, out int[] edges)
    {
        int mask = Mc33CaseTable.Classify(corners, isoValue);
        if (Mc33UnambiguousTiling.TryGet(mask, out edges)) return true;
        if (Mc33CaseTable.Get(mask).Family == 3)
        {
            edges = Mc33Family3Tiling.Select(corners, isoValue);
            return true;
        }

        // Incomplete MC33 cases must never be silently replaced with an unrelated triangulation.
        edges = [];
        return false;
    }
}
