using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

/// <summary>Reproducible case-13 input vectors for an external Vega 5.5 oracle comparison.</summary>
public sealed class Mc33VegaCase13ReferenceVectorsTests
{
    [Theory]
    [InlineData(90)]
    [InlineData(165)]
    public void Family13VectorsRemainDeterministicAndLocallyManifold(int mask)
    {
        for (int seed = 0; seed < 64; seed++)
        {
            short[] corners = CreateCorners(mask, seed);
            int[] first = Mc33VegaTopologyAdapter.SelectMoprEdges(corners, 0);
            int[] second = Mc33VegaTopologyAdapter.SelectMoprEdges(corners, 0);
            Assert.Equal(first, second);
            Assert.NotEmpty(first);
            Assert.Equal(0, first.Length % 3);
            var counts = new Dictionary<(int A, int B), int>();
            for (int i = 0; i < first.Length; i += 3)
            {
                Assert.True(first[i] != first[i + 1] && first[i] != first[i + 2] && first[i + 1] != first[i + 2]);
                for (int e = 0; e < 3; e++)
                {
                    int a = first[i + e], b = first[i + (e + 1) % 3];
                    var key = a < b ? (a, b) : (b, a);
                    counts[key] = counts.GetValueOrDefault(key) + 1;
                }
            }
            Assert.All(counts, pair => Assert.InRange(pair.Value, 1, 2));
        }
    }

    private static short[] CreateCorners(int mask, int seed)
    {
        var corners = new short[8];
        for (int i = 0; i < 8; i++)
        {
            // Integer-only generation is portable across runtime and native reference harnesses.
            int magnitude = 1 + ((seed * 37 + i * 53 + seed * i * 11) % 251);
            corners[i] = (short)((mask & (1 << i)) != 0 ? magnitude : -magnitude);
        }
        return corners;
    }
}
