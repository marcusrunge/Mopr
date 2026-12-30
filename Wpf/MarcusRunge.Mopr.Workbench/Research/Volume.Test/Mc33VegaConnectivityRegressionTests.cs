using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

/// <summary>Exercises actual triangle connectivity across all binary masks and nonuniform scalar magnitudes.</summary>
public sealed class Mc33VegaConnectivityRegressionTests
{
    [Fact]
    public void AllMasksWithNonuniformMagnitudesHaveValidCrossingEdgesAndTriangles()
    {
        for (int mask = 0; mask < 256; mask++)
        for (int variant = 0; variant < 4; variant++)
        {
            // Distinct magnitudes exercise ambiguity decisions without introducing exact iso ties.
            short[] corners = new short[8];
            for (int c = 0; c < 8; c++)
            {
                bool high = (mask & (1 << c)) != 0;
                int magnitude = variant switch
                {
                    0 => 10,
                    1 => 1 + (c * 17 + 3) % 89,
                    2 => 1 + ((7 - c) * 23 + 11) % 101,
                    _ => 1 + (c * c * 13 + 7) % 127
                };
                corners[c] = (short)(high ? magnitude : -magnitude);
            }

            int[] edges = Mc33VegaTopologyAdapter.SelectMoprEdges(corners, 0);
            Assert.True(edges.Length % 3 == 0, $"Mask {mask}, variant {variant}: incomplete triangles.");
            if (mask is 0 or 255) { Assert.Empty(edges); continue; }
            Assert.NotEmpty(edges);
            for (int t = 0; t < edges.Length; t += 3)
            {
                int a = edges[t], b = edges[t + 1], c = edges[t + 2];
                Assert.InRange(a, 0, 12);
                Assert.InRange(b, 0, 12);
                Assert.InRange(c, 0, 12);
                Assert.True(a != b && a != c && b != c, $"Mask {mask}, variant {variant}: repeated triangle edge.");
                foreach (int edge in new[] { a, b, c })
                {
                    if (edge == 12) continue;
                    var (u, v) = Mc33CellTopology.Edge(edge);
                    Assert.True((corners[u] > 0) != (corners[v] > 0),
                        $"Mask {mask}, variant {variant}: edge {edge} has no isovalue crossing.");
                }
            }
        }
    }
}
