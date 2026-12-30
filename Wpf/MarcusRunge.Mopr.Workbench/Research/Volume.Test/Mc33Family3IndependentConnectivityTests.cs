using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

/// <summary>Independent Lewiner connectivity reference for MC33 family 3 ambiguous-face cases.</summary>
public sealed class Mc33Family3IndependentConnectivityTests
{
    [Fact]
    public void AmbiguousFaceTrianglesMatchIndependentReference()
    {
        (int Mask, int Variant, string Expected)[] scenarios =
        [
        (5, 0, "0,1,10,0,8,10,2,3,10,3,8,10"),
        (5, 1, "0,3,8,1,2,10"),
        (10, 0, "0,3,11,0,9,11,1,2,11,1,9,11"),
        (10, 1, "0,1,9,2,3,11"),
        (18, 0, "0,1,7,0,7,8,1,7,9,4,7,9"),
        (18, 1, "0,1,9,4,7,8"),
        (24, 0, "2,3,8,2,4,7,2,4,8,2,7,11"),
        (24, 1, "2,3,11,4,7,8"),
        (33, 0, "0,3,9,3,4,5,3,4,8,3,5,9"),
        (33, 1, "0,3,8,4,5,9"),
        (36, 0, "1,2,4,1,4,9,2,4,10,4,5,10"),
        (36, 1, "1,2,10,4,5,9"),
        (66, 0, "0,1,6,0,6,9,1,6,10,5,6,9"),
        (66, 1, "0,1,9,5,6,10"),
        (72, 0, "2,3,5,2,5,10,3,5,11,5,6,11"),
        (72, 1, "2,3,11,5,6,10"),
        (80, 0, "4,5,8,5,8,10,6,7,8,6,8,10"),
        (80, 1, "4,7,8,5,6,10"),
        (95, 0, "4,5,9,6,7,11"),
        (95, 1, "4,7,11,4,9,11,5,6,11,5,9,11"),
        (123, 0, "1,2,10,6,7,11"),
        (123, 1, "1,2,7,1,7,10,2,7,11,6,7,10"),
        (126, 0, "0,3,8,6,7,11"),
        (126, 1, "0,3,6,0,6,8,3,6,11,6,7,8"),
        (129, 0, "0,3,6,0,6,8,3,6,11,6,7,8"),
        (129, 1, "0,3,8,6,7,11"),
        (132, 0, "1,2,7,1,7,10,2,7,11,6,7,10"),
        (132, 1, "1,2,10,6,7,11"),
        (160, 0, "4,7,11,4,9,11,5,6,11,5,9,11"),
        (160, 1, "4,5,9,6,7,11"),
        (175, 0, "4,7,8,5,6,10"),
        (175, 1, "4,5,8,5,8,10,6,7,8,6,8,10"),
        (183, 0, "2,3,11,5,6,10"),
        (183, 1, "2,3,5,2,5,10,3,5,11,5,6,11"),
        (189, 0, "0,1,9,5,6,10"),
        (189, 1, "0,1,6,0,6,9,1,6,10,5,6,9"),
        (219, 0, "1,2,10,4,5,9"),
        (219, 1, "1,2,4,1,4,9,2,4,10,4,5,10"),
        (222, 0, "0,3,8,4,5,9"),
        (222, 1, "0,3,9,3,4,5,3,4,8,3,5,9"),
        (231, 0, "2,3,11,4,7,8"),
        (231, 1, "2,3,8,2,4,7,2,4,8,2,7,11"),
        (237, 0, "0,1,9,4,7,8"),
        (237, 1, "0,1,7,0,7,8,1,7,9,4,7,9"),
        (245, 0, "0,1,9,2,3,11"),
        (245, 1, "0,3,11,0,9,11,1,2,11,1,9,11"),
        (250, 0, "0,3,8,1,2,10"),
        (250, 1, "0,1,10,0,8,10,2,3,10,3,8,10")
        ];
        foreach (var scenario in scenarios)
        {
            short[] values = new short[8];
            for (int c = 0; c < 8; c++)
                values[c] = (short)(((scenario.Mask & (1 << c)) != 0)
                    ? (scenario.Variant == 0 ? 100 : 10)
                    : (scenario.Variant == 0 ? -10 : -100));
            int[] actual = Mc33VegaTopologyAdapter.SelectMoprEdges(values, 0);
            // Two valid triangulations can use different internal diagonals.
            // Compare the boundary graph, which determines face connectivity instead.
            int[] expected = scenario.Expected.Split(',').Select(int.Parse).ToArray();
            Assert.Equal(BoundaryEdges(expected), BoundaryEdges(actual));
        }
    }

    private static string[] BoundaryEdges(int[] triangles)
    {
        var counts = new Dictionary<(int A, int B), int>();
        for (int t = 0; t < triangles.Length; t += 3)
        for (int e = 0; e < 3; e++)
        {
            int a = triangles[t + e], b = triangles[t + (e + 1) % 3];
            var key = a < b ? (a, b) : (b, a);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        return counts.Where(pair => pair.Value == 1)
            .Select(pair => $"{pair.Key.A},{pair.Key.B}")
            .OrderBy(key => key, StringComparer.Ordinal).ToArray();
    }

}
