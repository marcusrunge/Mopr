namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Sorted projected slice offsets and geometrical spacing findings, without DICOM instance inference.</summary>
public sealed record SlicePositionResult(double[] SortedOffsets, int[] SortedOriginalIndices, bool HasDuplicates, bool IsUniform, double? NominalSpacing)
{
    public bool IsNonUniform => !HasDuplicates && !IsUniform;
}

public static class SlicePositions
{
    public static SlicePositionResult Analyze(IReadOnlyList<Vector3D> positions, Vector3D normal, double absoluteTolerance = 1e-5, double relativeTolerance = 1e-6)
    {
        ArgumentNullException.ThrowIfNull(positions);
        if (positions.Count < 2) throw new ArgumentException("At least two slice positions are required.", nameof(positions));
        if (!double.IsFinite(absoluteTolerance) || absoluteTolerance < 0 || !double.IsFinite(relativeTolerance) || relativeTolerance < 0) throw new ArgumentOutOfRangeException(nameof(absoluteTolerance), "Tolerances must be finite and nonnegative.");
        var unit = normal.Unit();
        var ordered = new (double Offset, int Index)[positions.Count];
        for (int i = 0; i < positions.Count; i++)
        {
            if (!positions[i].IsFinite) throw new ArgumentException("Slice positions must be finite.", nameof(positions));
            double offset = positions[i].Dot(unit);
            if (!double.IsFinite(offset)) throw new ArgumentException("Projected slice position must be finite.", nameof(positions));
            ordered[i] = (offset, i);
        }
        Array.Sort(ordered, (a, b) => a.Offset.CompareTo(b.Offset));
        var offsets = ordered.Select(x => x.Offset).ToArray();
        var indices = ordered.Select(x => x.Index).ToArray();
        double nominal = offsets[1] - offsets[0];
        bool duplicates = false, uniform = true;
        for (int i = 1; i < offsets.Length; i++)
        {
            double gap = offsets[i] - offsets[i - 1];
            // Compare a local gap, not absolute patient coordinates, to avoid false duplicates far from the origin.
            double duplicateLimit = absoluteTolerance + relativeTolerance * Math.Abs(gap);
            if (gap <= duplicateLimit) duplicates = true;
            if (Math.Abs(gap - nominal) > absoluteTolerance + relativeTolerance * Math.Max(Math.Abs(gap), Math.Abs(nominal))) uniform = false;
        }
        return new(offsets, indices, duplicates, !duplicates && uniform, duplicates ? null : nominal);
    }
}
