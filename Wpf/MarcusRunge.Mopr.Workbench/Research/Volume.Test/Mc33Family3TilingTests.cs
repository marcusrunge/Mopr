using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33Family3TilingTests
{
    private static short[] Values(int mask, short positive = 100, short negative = -100)
        => Enumerable.Range(0, 8).Select(c => (mask & (1 << c)) != 0 ? positive : negative).ToArray();

    [Fact] public void EveryFamily3ConfigurationProducesValidTriangles()
    {
        int count = 0;
        for (int mask = 0; mask < 256; mask++)
        {
            if (Mc33CaseTable.Get(mask).Family != 3) continue;
            count++;
            var edges = Mc33Family3Tiling.Select(Values(mask), 0);
            Assert.Contains(edges.Length, new[] { 6, 12 });
            foreach (int edge in edges)
            {
                var (a, b) = Mc33CellTopology.Edge(edge);
                Assert.NotEqual((mask >> a) & 1, (mask >> b) & 1);
            }
        }
        Assert.Equal(24, count);
    }

    [Fact] public void AsymptoticDeciderSelectsDifferentTopologies()
    {
        var positiveConnected = Values(5, 100, -10);
        var positiveSeparated = Values(5, 10, -100);
        Assert.Equal(12, Mc33Family3Tiling.Select(positiveConnected, 0).Length);
        Assert.Equal(6, Mc33Family3Tiling.Select(positiveSeparated, 0).Length);
    }

    [Fact] public void ComplementaryMaskRespectsTheSamePhysicalFaceDecision()
    {
        var positiveConnected = Values(10, 100, -10);
        var positiveSeparated = Values(10, 10, -100);
        Assert.Equal(12, Mc33Family3Tiling.Select(positiveConnected, 0).Length);
        Assert.Equal(6, Mc33Family3Tiling.Select(positiveSeparated, 0).Length);
    }

    [Fact] public void SignedTest3ConfigurationsMatchReferenceTriangleCounts()
    {
        // Reference: Lewiner MC33, cross-checked for all family-3 masks with two asymmetric scalar assignments.
        int checkedCases = 0;
        for (int mask = 0; mask < 256; mask++)
        {
            var (family, configuration) = Mc33CaseTable.Get(mask);
            if (family != 3) continue;
            int signedFace = Mc33LookupTables.Get("TEST3").At(configuration);
            foreach (var (positive, negative) in new (short Positive, short Negative)[] { (100, -10), (10, -100) })
            {
                var values = Values(mask, positive, negative);
                int triangleCount = Mc33Family3Tiling.Select(values, 0).Length / 3;
                bool positiveDominant = positive > -negative;
                bool positiveConnects = signedFace > 0 ? positiveDominant : !positiveDominant;
                Assert.Equal(positiveConnects ? 4 : 2, triangleCount);
                checkedCases++;
            }
        }
        Assert.Equal(48, checkedCases);
    }

    [Fact] public void ExactSaddleTieIsDeterministic()
    {
        var values = Values(5);
        Assert.Equal(Mc33Family3Tiling.Select(values, 0), Mc33Family3Tiling.Select(values, 0));
    }

    [Fact] public void OtherFamiliesAndInvalidValuesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Mc33Family3Tiling.Select(Values(1), 0));
        Assert.Throws<ArgumentException>(() => Mc33Family3Tiling.Select([1, -1], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33Family3Tiling.Select(Values(5), double.NaN));
    }
}
