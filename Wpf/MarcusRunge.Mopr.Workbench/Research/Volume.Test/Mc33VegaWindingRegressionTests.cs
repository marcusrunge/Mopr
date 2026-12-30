using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33VegaWindingRegressionTests
{
    [Fact]
    public void ComplementarySingleCornerCasesHaveOppositeWinding()
    {
        double[] positive = [-1, 1, 1, 1, 1, 1, 1, 1];
        double[] negative = [1, -1, -1, -1, -1, -1, -1, -1];
        int[] first = Mc33VegaCaseSelector.Select(positive);
        int[] second = Mc33VegaCaseSelector.Select(negative);
        Assert.Equal(3, first.Length);
        Assert.Equal(3, second.Length);
        Assert.Equal(first.OrderBy(x => x), second.OrderBy(x => x));
        Assert.Contains(Enumerable.Range(0, 3), shift =>
            first[0] == second[shift] && first[1] == second[(shift + 2) % 3] && first[2] == second[(shift + 1) % 3]);
    }
}
