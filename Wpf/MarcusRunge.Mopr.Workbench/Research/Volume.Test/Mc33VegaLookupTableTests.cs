using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33VegaLookupTableTests
{
    [Fact] public void AllEntriesHaveValidUnsignedShortValues()
    {
        for (int i = 0; i < Mc33VegaLookupTable.EntryCount; i++)
            Assert.InRange((int)Mc33VegaLookupTable.Get(i), 0, ushort.MaxValue);
    }

    [Fact] public void CorrectedCase135PatternOffsetsArePresent()
    {
        Assert.Equal(0x1A65, Mc33VegaLookupTable.Get(2206));
        Assert.Equal(0x1A65, Mc33VegaLookupTable.Get(2286));
        Assert.Equal(0x01A7, Mc33VegaLookupTable.Get(2309));
    }

    [Fact] public void OutOfRangeIndexesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33VegaLookupTable.Get(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33VegaLookupTable.Get(Mc33VegaLookupTable.EntryCount));
    }
}
