using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

/// <summary>Regression fixtures generated with scikit-image 0.26.0 Lewiner MC33, allow_degenerate=false.</summary>
public sealed class Mc33ReferenceRegressionTests
{
    private static readonly int[] PositiveDominant =
    [
        0, 1, 1, 2, 1, 4, 2, 3, 1, 2, 4, 3, 2, 3, 3, 2,
        1, 2, 4, 3, 6, 5, 5, 4, 4, 3, 5, 4, 5, 4, 4, 3,
        1, 4, 2, 3, 4, 5, 3, 4, 6, 5, 5, 4, 5, 4, 4, 3,
        2, 3, 3, 2, 5, 4, 4, 3, 5, 4, 4, 3, 4, 3, 3, 2,
        1, 6, 4, 5, 2, 5, 3, 4, 4, 5, 5, 4, 3, 4, 4, 3,
        4, 5, 5, 4, 5, 4, 4, 3, 5, 4, 4, 3, 4, 3, 3, 2,
        2, 5, 3, 4, 3, 4, 2, 3, 5, 4, 4, 3, 4, 3, 3, 2,
        3, 4, 4, 3, 4, 3, 3, 2, 4, 3, 3, 2, 3, 2, 2, 1,
        1, 4, 6, 5, 4, 5, 5, 4, 2, 3, 5, 4, 3, 4, 4, 3,
        2, 3, 5, 4, 5, 4, 4, 3, 3, 2, 4, 3, 4, 3, 3, 2,
        4, 5, 5, 4, 5, 4, 4, 3, 5, 4, 4, 3, 4, 3, 3, 2,
        3, 4, 4, 3, 4, 3, 3, 2, 4, 3, 3, 2, 3, 2, 2, 1,
        2, 5, 5, 4, 3, 4, 4, 3, 3, 4, 4, 3, 2, 3, 3, 2,
        3, 4, 4, 3, 4, 3, 3, 2, 4, 3, 3, 2, 3, 2, 2, 1,
        3, 4, 4, 3, 4, 3, 3, 2, 4, 3, 3, 2, 3, 2, 2, 1,
        2, 3, 3, 2, 3, 2, 2, 1, 3, 2, 2, 1, 2, 1, 1, 0
    ];

    private static readonly int[] NegativeDominant =
    [
        0, 1, 1, 2, 1, 2, 2, 3, 1, 2, 2, 3, 2, 3, 3, 2,
        1, 2, 2, 3, 2, 3, 3, 4, 2, 3, 3, 4, 3, 4, 4, 3,
        1, 2, 2, 3, 2, 3, 3, 4, 2, 3, 3, 4, 3, 4, 4, 3,
        2, 3, 3, 2, 3, 4, 4, 3, 3, 4, 4, 3, 4, 5, 5, 2,
        1, 2, 2, 3, 2, 3, 3, 4, 2, 3, 3, 4, 3, 4, 4, 3,
        2, 3, 3, 4, 3, 4, 4, 5, 3, 4, 4, 5, 4, 5, 5, 4,
        2, 3, 3, 4, 3, 4, 2, 3, 3, 4, 4, 5, 4, 5, 3, 2,
        3, 4, 4, 3, 4, 5, 3, 2, 4, 5, 5, 4, 5, 6, 4, 1,
        1, 2, 2, 3, 2, 3, 3, 4, 2, 3, 3, 4, 3, 4, 4, 3,
        2, 3, 3, 4, 3, 4, 4, 5, 3, 2, 4, 3, 4, 3, 5, 2,
        2, 3, 3, 4, 3, 4, 4, 5, 3, 4, 4, 5, 4, 5, 5, 4,
        3, 4, 4, 3, 4, 5, 5, 4, 4, 3, 5, 2, 5, 4, 6, 1,
        2, 3, 3, 4, 3, 4, 4, 5, 3, 4, 4, 5, 2, 3, 3, 2,
        3, 4, 4, 5, 4, 5, 5, 6, 4, 3, 5, 4, 3, 2, 4, 1,
        3, 4, 4, 5, 4, 5, 3, 4, 4, 5, 5, 6, 3, 4, 2, 1,
        2, 3, 3, 2, 3, 4, 2, 1, 3, 2, 4, 1, 2, 1, 1, 0
    ];

    private static short[] Values(int mask, short positive, short negative)
        => Enumerable.Range(0, 8).Select(c => (mask & (1 << c)) != 0 ? positive : negative).ToArray();

    [Fact] public void SupportedMasksMatchReferenceTriangleCounts()
    {
        int checkedCases = 0;
        for (int mask = 0; mask < 256; mask++)
        {
            foreach (var (positive, negative, reference) in new (short Positive, short Negative, int[] Reference)[]
            {
                (100, -10, PositiveDominant), (10, -100, NegativeDominant)
            })
            {
                bool supported = Mc33TilingSelector.TrySelect(Values(mask, positive, negative), 0, out var edges);
                if (!supported) continue;
                Assert.Equal(reference[mask], edges.Length / 3);
                checkedCases++;
            }
        }
        Assert.Equal(304, checkedCases);
    }

    [Fact] public void UnsupportedMasksAreExplicitlyRejectedRatherThanApproximated()
    {
        int rejected = 0;
        for (int mask = 0; mask < 256; mask++)
        {
            if (Mc33TilingSelector.TrySelect(Values(mask, 100, -10), 0, out _)) continue;
            rejected++;
        }
        Assert.Equal(104, rejected);
    }
}
