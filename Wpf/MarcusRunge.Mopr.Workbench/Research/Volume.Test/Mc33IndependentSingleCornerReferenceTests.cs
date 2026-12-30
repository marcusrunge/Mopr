using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

/// <summary>Independent Lewiner reference for all isolated-corner configurations and complements.</summary>
public sealed class Mc33IndependentSingleCornerReferenceTests
{
    [Fact]
    public void SingleCornerAndComplementTrianglesMatchIndependentReference()
    {
        (int Corner, bool Invert, int A, int B, int C)[] cases =
        [
        (0, false, 0, 3, 8),
        (0, true, 0, 3, 8),
        (1, false, 0, 1, 9),
        (1, true, 0, 1, 9),
        (2, false, 1, 2, 10),
        (2, true, 1, 2, 10),
        (3, false, 2, 3, 11),
        (3, true, 2, 3, 11),
        (4, false, 4, 7, 8),
        (4, true, 4, 7, 8),
        (5, false, 4, 5, 9),
        (5, true, 4, 5, 9),
        (6, false, 5, 6, 10),
        (6, true, 5, 6, 10),
        (7, false, 6, 7, 11),
        (7, true, 6, 7, 11)
        ];

        foreach (var scenario in cases)
        {
            short[] values = new short[8];
            Array.Fill(values, (short)(scenario.Invert ? 10 : -10));
            values[scenario.Corner] = (short)(scenario.Invert ? -10 : 10);
            int[] actual = Mc33VegaTopologyAdapter.SelectMoprEdges(values, 0);
            Assert.Equal(3, actual.Length);
            Assert.Equal(new[] { scenario.A, scenario.B, scenario.C }, actual.OrderBy(x => x));
        }
    }
}
