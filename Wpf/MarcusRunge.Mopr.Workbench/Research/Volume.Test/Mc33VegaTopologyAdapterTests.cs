using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33VegaTopologyAdapterTests
{
    [Fact] public void EveryVegaEdgeMapsToTheSamePhysicalEndpoints()
    {
        int[] a = [0, 1, 3, 0, 4, 5, 7, 4, 0, 1, 2, 3];
        int[] b = [1, 2, 2, 3, 5, 6, 6, 7, 4, 5, 6, 7];
        for (int i = 0; i < 12; i++)
        {
            var (mappedA, mappedB) = Mc33CellTopology.Edge(Mc33VegaTopologyAdapter.Edge(i));
            int expectedA = Mc33VegaTopologyAdapter.Corner(a[i]);
            int expectedB = Mc33VegaTopologyAdapter.Corner(b[i]);
            Assert.True((mappedA == expectedA && mappedB == expectedB) || (mappedA == expectedB && mappedB == expectedA));
        }
    }

    [Fact] public void SignedValuesUseVegaCornerOrder()
    {
        short[] mopr = [0, 10, 20, 30, 40, 50, 60, 70];
        Span<double> actual = stackalloc double[8];
        Mc33VegaTopologyAdapter.ToVegaSignedValues(mopr, 5, actual);
        Assert.Equal(new double[] { 5, -25, -65, -35, -5, -15, -55, -45 }, actual.ToArray());
    }

    [Fact] public void EmptyAndFullCubesProduceNoEdges()
    {
        Assert.Empty(Mc33VegaTopologyAdapter.SelectMoprEdges(new short[8], 10));
        Assert.Empty(Mc33VegaTopologyAdapter.SelectMoprEdges(new short[8], -10));
    }

    [Fact] public void InteriorVertexKeepsItsSpecialIndex()
    {
        Assert.Equal(12, Mc33VegaTopologyAdapter.Edge(12));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33VegaTopologyAdapter.Edge(13));
    }
}
