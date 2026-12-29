using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33Family4TilingTests
{
    private static readonly int[] Masks = [20, 40, 65, 125, 130, 190, 215, 235];
    private static readonly int[] PositiveDominant = [6, 6, 6, 2, 6, 2, 2, 2];
    private static readonly int[] NegativeDominant = [2, 2, 2, 6, 2, 6, 6, 6];
    private static short[] Values(int mask, short high, short low)
        => Enumerable.Range(0, 8).Select(c => (mask & (1 << c)) != 0 ? high : low).ToArray();

    [Fact] public void AllEightTwoLevelCasesMatchReference()
    {
        for (int i = 0; i < Masks.Length; i++)
        {
            Assert.True(Mc33Family4Tiling.TrySelect(Values(Masks[i], 100, -10), 0, out var first));
            Assert.True(Mc33Family4Tiling.TrySelect(Values(Masks[i], 10, -100), 0, out var second));
            Assert.Equal(PositiveDominant[i], first.Length / 3);
            Assert.Equal(NegativeDominant[i], second.Length / 3);
        }
    }

    [Fact] public void UnequalMagnitudesWithinOneSignGroupAreRejected()
    {
        var values = Values(20, 100, -10);
        values[2] = 101;
        Assert.False(Mc33Family4Tiling.TrySelect(values, 0, out var edges));
        Assert.Empty(edges);
    }

    [Fact] public void InteriorTieIsRejectedUntilItsTopologyIsResolved()
    {
        Assert.False(Mc33Family4Tiling.TrySelect(Values(20, 100, -100), 0, out var edges));
        Assert.Empty(edges);
    }

    [Fact] public void OtherFamiliesAndInvalidIsovaluesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Mc33Family4Tiling.TrySelect(Values(1, 100, -10), 0, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33Family4Tiling.TrySelect(Values(20, 100, -10), double.NaN, out _));
    }
}
