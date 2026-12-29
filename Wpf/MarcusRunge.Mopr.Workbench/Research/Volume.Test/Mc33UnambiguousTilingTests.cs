using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33UnambiguousTilingTests
{
    [Fact] public void EverySupportedMaskProducesValidCrossingTriangles()
    {
        int supported = 0;
        for (int mask = 0; mask < 256; mask++)
        {
            bool success = Mc33UnambiguousTiling.TryGet(mask, out var edges);
            var (family, _) = Mc33CaseTable.Get(mask);
            bool expected = family is 0 or 1 or 2 or 5 or 8 or 9 or 11 or 14;
            Assert.Equal(expected, success);
            if (!success) { Assert.Empty(edges); continue; }
            supported++;
            Assert.Equal(0, edges.Length % 3);
            foreach (int edge in edges)
            {
                var (a, b) = Mc33CellTopology.Edge(edge);
                Assert.NotEqual((mask >> a) & 1, (mask >> b) & 1);
            }
        }
        Assert.Equal(128, supported);
    }

    [Fact] public void EmptyAndFullMasksHaveNoTriangles()
    {
        Assert.True(Mc33UnambiguousTiling.TryGet(0, out var empty));
        Assert.True(Mc33UnambiguousTiling.TryGet(255, out var full));
        Assert.Empty(empty);
        Assert.Empty(full);
    }

    [Fact] public void OnePositiveCornerProducesOneTriangle()
    {
        Assert.True(Mc33UnambiguousTiling.TryGet(1, out var edges));
        Assert.Equal(3, edges.Length);
        Assert.Equal(3, edges.Distinct().Count());
    }

    [Fact] public void AmbiguousCasesAreNotSilentlyTriangulated()
    {
        int ambiguous = Enumerable.Range(0, 256).First(mask => Mc33CaseTable.Get(mask).Family == 13);
        Assert.False(Mc33UnambiguousTiling.TryGet(ambiguous, out var edges));
        Assert.Empty(edges);
    }

    [Fact] public void InvalidMasksAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33UnambiguousTiling.TryGet(-1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33UnambiguousTiling.TryGet(256, out _));
    }
}
