using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33LookupTablesTests
{
    [Fact] public void AllMc33DecisionAndTilingTablesAreAvailable()
    {
        Assert.Equal(46, Mc33LookupTables.Names.Count);
        Assert.Contains("TEST3", Mc33LookupTables.Names);
        Assert.Contains("TEST13", Mc33LookupTables.Names);
        Assert.Contains("SUBCONFIG13", Mc33LookupTables.Names);
        Assert.Contains("TILING13_5_2", Mc33LookupTables.Names);
    }

    [Fact] public void EveryTableHasConsistentDimensionsAndData()
    {
        foreach (var name in Mc33LookupTables.Names)
        {
            var table = Mc33LookupTables.Get(name);
            int length = 1;
            foreach (int dimension in table.Shape)
            {
                Assert.True(dimension > 0);
                length = checked(length * dimension);
            }
            Assert.Equal(length, table.Values.Length);
        }
    }

    [Fact] public void SignedDecisionValuesAndTilingEdgesArePreserved()
    {
        var test4 = Mc33LookupTables.Get("TEST4");
        Assert.Equal(7, test4.At(0));
        Assert.Equal(-7, test4.At(4));
        var tiling1 = Mc33LookupTables.Get("TILING1");
        Assert.Equal(0, tiling1.At(0, 0));
        Assert.Equal(8, tiling1.At(0, 1));
        Assert.Equal(3, tiling1.At(0, 2));
    }

    [Fact] public void InvalidTableNamesAndIndicesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33LookupTables.Get("MISSING"));
        var table = Mc33LookupTables.Get("TILING1");
        Assert.Throws<ArgumentException>(() => table.At(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => table.At(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => table.At(0, 3));
    }
}
