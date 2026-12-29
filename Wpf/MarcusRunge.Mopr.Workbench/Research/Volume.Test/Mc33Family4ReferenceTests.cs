using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

/// <summary>Family-4 reference fixtures from scikit-image 0.26.0 Lewiner MC33, allow_degenerate=false.</summary>
public sealed class Mc33Family4ReferenceTests
{
    private static readonly int[] Masks = [20, 40, 65, 125, 130, 190, 215, 235];
    private static readonly int[] PositiveDominantTriangles = [6, 6, 6, 2, 6, 2, 2, 2];
    private static readonly int[] NegativeDominantTriangles = [2, 2, 2, 6, 2, 6, 6, 6];

    private static short[] Values(int mask, short inside, short outside)
        => Enumerable.Range(0, 8).Select(c => (mask & (1 << c)) != 0 ? inside : outside).ToArray();

    [Fact] public void Family4ReferenceFixturesCoverAllEightConfigurations()
    {
        Assert.Equal(8, Masks.Length);
        for (int index = 0; index < Masks.Length; index++)
        {
            var (family, _) = Mc33CaseTable.Get(Masks[index]);
            Assert.Equal(4, family);
            Assert.Contains(PositiveDominantTriangles[index], new[] { 2, 6 });
            Assert.Contains(NegativeDominantTriangles[index], new[] { 2, 6 });
            Assert.NotEqual(PositiveDominantTriangles[index], NegativeDominantTriangles[index]);
        }
    }

    [Fact] public void Family4MustRemainUnsupportedUntilInteriorDecisionIsImplemented()
    {
        foreach (int mask in Masks)
        {
            Assert.False(Mc33TilingSelector.TrySelect(Values(mask, 100, -10), 0, out var first));
            Assert.False(Mc33TilingSelector.TrySelect(Values(mask, 10, -100), 0, out var second));
            Assert.Empty(first);
            Assert.Empty(second);
        }
    }

    [Fact] public void ReferenceFixturesHaveExpectedTrilinearCornerSigns()
    {
        foreach (int mask in Masks)
        {
            foreach (var (inside, outside) in new (short Inside, short Outside)[] { (100, -10), (10, -100) })
            {
                var values = Values(mask, inside, outside);
                var field = new Mc33TrilinearField(values, 0);
                for (int corner = 0; corner < 8; corner++)
                {
                    var (x, y, z) = Mc33CellTopology.Corner(corner);
                    Assert.Equal(values[corner] > 0, field.Evaluate(x, y, z) > 0);
                }
            }
        }
    }
}
