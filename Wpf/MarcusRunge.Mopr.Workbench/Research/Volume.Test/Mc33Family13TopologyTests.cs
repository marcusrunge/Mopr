using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

/// <summary>Local manifold invariants for the two checkerboard configurations of MC33 family 13.</summary>
public sealed class Mc33Family13TopologyTests
{
    [Theory]
    [InlineData(90)]
    [InlineData(165)]
    public void Family13TriangulationsHaveNoNonManifoldInternalEdges(int mask)
    {
        for (int variant = 0; variant < 6; variant++)
        {
            short[] values = new short[8];
            for (int c = 0; c < 8; c++)
            {
                int magnitude = variant switch
                {
                    0 => 10,
                    1 => 100,
                    2 => 1 + (c * 17 + 3) % 89,
                    3 => 1 + ((7 - c) * 23 + 11) % 101,
                    4 => 1 + (c * c * 13 + 7) % 127,
                    _ => 1 + (c * 31 + 19) % 127
                };
                values[c] = (short)(((mask & (1 << c)) != 0) ? magnitude : -magnitude);
            }

            int[] triangles = Mc33VegaTopologyAdapter.SelectMoprEdges(values, 0);
            Assert.NotEmpty(triangles);
            Assert.Equal(0, triangles.Length % 3);
            var edgeCounts = new Dictionary<(int A, int B), int>();
            for (int t = 0; t < triangles.Length; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = triangles[t + e], b = triangles[t + (e + 1) % 3];
                Assert.NotEqual(a, b);
                var key = a < b ? (a, b) : (b, a);
                edgeCounts[key] = edgeCounts.GetValueOrDefault(key) + 1;
            }
            Assert.All(edgeCounts, pair => Assert.InRange(pair.Value, 1, 2));
            Assert.Contains(edgeCounts, pair => pair.Value == 1);
        }
    }
}
