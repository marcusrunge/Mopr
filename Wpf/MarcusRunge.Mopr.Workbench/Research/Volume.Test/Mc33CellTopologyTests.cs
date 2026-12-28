using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33CellTopologyTests
{
    private static ScalarVolume Volume() => new(4, 4, 4, new VolumeGeometry(new(0, 0, 0), new(1, 1, 1), VolumeOrientation.Identity));

    [Fact] public void EveryEdgeJoinsAdjacentDistinctCorners()
    {
        var keys = new HashSet<(int, int)>();
        for (int edge = 0; edge < 12; edge++)
        {
            var (a, b) = Mc33CellTopology.Edge(edge);
            Assert.NotEqual(a, b);
            var ca = Mc33CellTopology.Corner(a); var cb = Mc33CellTopology.Corner(b);
            Assert.Equal(1, Math.Abs(ca.X - cb.X) + Math.Abs(ca.Y - cb.Y) + Math.Abs(ca.Z - cb.Z));
            Assert.True(keys.Add((Math.Min(a, b), Math.Max(a, b))));
        }
    }

    [Fact] public void AllFacesHaveFourDistinctCornersAndFourCubeEdges()
    {
        for (int face = 0; face < 6; face++)
        {
            var corners = Enumerable.Range(0, 4).Select(p => Mc33CellTopology.FaceCorner(face, p)).ToArray();
            Assert.Equal(4, corners.Distinct().Count());
            for (int p = 0; p < 4; p++)
            {
                int a = corners[p], b = corners[(p + 1) % 4];
                Assert.Contains(Enumerable.Range(0, 12), e =>
                {
                    var (x, y) = Mc33CellTopology.Edge(e);
                    return (x == a && y == b) || (x == b && y == a);
                });
            }
        }
    }

    [Fact] public void AdjacentCellsReuseIdenticalGlobalEdgeKeys()
    {
        var volume = Volume();
        // The edge from (1,0,0) to (1,1,0) is shared by adjacent cells in X.
        Assert.Equal(Mc33CellTopology.GlobalEdgeKey(0, 0, 0, 1, volume), Mc33CellTopology.GlobalEdgeKey(1, 0, 0, 3, volume));
        // The edge from (0,1,0) to (1,1,0) is shared by adjacent cells in Y.
        Assert.Equal(Mc33CellTopology.GlobalEdgeKey(0, 0, 0, 2, volume), Mc33CellTopology.GlobalEdgeKey(0, 1, 0, 0, volume));
    }

    [Fact] public void InvalidTopologyIndicesAndCellsAreRejected()
    {
        var volume = Volume();
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33CellTopology.Corner(8));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33CellTopology.Edge(12));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33CellTopology.FaceCorner(6, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33CellTopology.GlobalEdgeKey(-1, 0, 0, 0, volume));
    }
}
