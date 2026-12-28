using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33CaseTableTests
{
    [Fact] public void EveryCubeMaskHasAValidFamilyAndConfiguration()
    {
        for (int mask = 0; mask < 256; mask++)
        {
            var (family, configuration) = Mc33CaseTable.Get(mask);
            Assert.InRange(family, 0, 14);
            if (family == 0) Assert.Equal(-1, configuration);
            else Assert.True(configuration >= 0);
        }
    }

    [Fact] public void EmptyAndFullCubesBelongToFamilyZero()
    {
        Assert.Equal((0, -1), Mc33CaseTable.Get(0));
        Assert.Equal((0, -1), Mc33CaseTable.Get(255));
    }

    [Fact] public void SinglePositiveCornerBelongsToFamilyOne()
    {
        for (int corner = 0; corner < 8; corner++) Assert.Equal(1, Mc33CaseTable.Get(1 << corner).Family);
    }

    [Fact] public void ClassificationUsesStrictlyGreaterThanIso()
    {
        short[] values = [0, 1, -1, 0, 2, 0, -2, 0];
        Assert.Equal((1 << 1) | (1 << 4), Mc33CaseTable.Classify(values, 0));
        Assert.Equal(0, Mc33CaseTable.Classify(values, 2));
        Assert.Throws<ArgumentException>(() => Mc33CaseTable.Classify([1, 2], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33CaseTable.Classify(values, double.NaN));
    }

    [Fact] public void InvalidMasksAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33CaseTable.Get(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33CaseTable.Get(256));
    }
}
