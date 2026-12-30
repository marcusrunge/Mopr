using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33VegaCaseSelectorTests
{
    [Fact] public void EveryBinaryConfigurationProducesACompletePattern()
    {
        for (int mask = 0; mask < 256; mask++)
        {
            double[] values = new double[8];
            for (int corner = 0; corner < 8; corner++) values[corner] = (mask & (1 << (7 - corner))) != 0 ? -10 : 100;
            int[] edges = Mc33VegaCaseSelector.Select(values);
            Assert.Equal(0, edges.Length % 3);
            Assert.All(edges, edge => Assert.InRange(edge, 0, 12));
            if (mask is 0 or 255) Assert.Empty(edges);
            else Assert.NotEmpty(edges);
        }
    }

    [Fact] public void InvalidValuesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Mc33VegaCaseSelector.Select(new double[7]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33VegaCaseSelector.Select(new double[] { double.PositiveInfinity, 0, 0, 0, 0, 0, 0, 0 }));
    }
}
