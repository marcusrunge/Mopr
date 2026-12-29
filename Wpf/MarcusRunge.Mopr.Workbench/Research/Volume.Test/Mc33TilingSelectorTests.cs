using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33TilingSelectorTests
{
    private static short[] Values(int mask, short inside = 100, short outside = -100)
        => Enumerable.Range(0, 8).Select(c => (mask & (1 << c)) != 0 ? inside : outside).ToArray();

    [Fact] public void All256MasksAreEitherHandledOrExplicitlyRejected()
    {
        int supported = 0, unsupported = 0;
        for (int mask = 0; mask < 256; mask++)
        {
            bool success = Mc33TilingSelector.TrySelect(Values(mask), 0, out var edges);
            int family = Mc33CaseTable.Get(mask).Family;
            Assert.Equal(family is 0 or 1 or 2 or 3 or 5 or 8 or 9 or 11 or 14, success);
            if (!success)
            {
                unsupported++;
                Assert.Empty(edges);
                continue;
            }

            supported++;
            Assert.Equal(0, edges.Length % 3);
            foreach (int edge in edges)
            {
                Assert.InRange(edge, 0, 11);
                var (a, b) = Mc33CellTopology.Edge(edge);
                Assert.NotEqual((mask >> a) & 1, (mask >> b) & 1);
            }
        }
        Assert.Equal(152, supported);
        Assert.Equal(104, unsupported);
    }

    [Fact] public void AmbiguousFamily3UsesScalarMagnitudesNotOnlyTheSignMask()
    {
        Assert.True(Mc33TilingSelector.TrySelect(Values(5, 100, -10), 0, out var connected));
        Assert.True(Mc33TilingSelector.TrySelect(Values(5, 10, -100), 0, out var separated));
        Assert.Equal(12, connected.Length);
        Assert.Equal(6, separated.Length);
    }

    [Fact] public void EmptyAndFullCellsHaveNoTriangles()
    {
        Assert.True(Mc33TilingSelector.TrySelect(Values(0), 0, out var empty));
        Assert.True(Mc33TilingSelector.TrySelect(Values(255), 0, out var full));
        Assert.Empty(empty);
        Assert.Empty(full);
    }

    [Fact] public void InvalidIsoAndCornerCountAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33TilingSelector.TrySelect(Values(5), double.NaN, out _));
        Assert.Throws<ArgumentException>(() => Mc33TilingSelector.TrySelect([1, -1], 0, out _));
    }
}
