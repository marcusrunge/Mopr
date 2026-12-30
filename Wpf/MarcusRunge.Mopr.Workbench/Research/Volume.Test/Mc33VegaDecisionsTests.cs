using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33VegaDecisionsTests
{
    [Theory]
    [InlineData(0, 0x84)]
    [InlineData(1, 0x42)]
    [InlineData(2, 0x12)]
    [InlineData(3, 0x81)]
    [InlineData(4, 0xA0)]
    [InlineData(5, 0x0A)]
    public void ZeroValuesUseReferenceFaceTieConvention(int face, int expected)
    {
        Assert.Equal(expected, Mc33VegaDecisions.FaceTest(face, new double[8]));
    }

    [Fact] public void FaceTestsReturnSixIndependentResults()
    {
        Span<int> results = stackalloc int[6];
        int sum = Mc33VegaDecisions.FaceTests(0xA5, new double[] { 1, -1, 1, -1, -1, 1, -1, 1 }, results);
        Assert.Equal(results.ToArray().Sum(), sum);
        Assert.All(results.ToArray(), value => Assert.InRange(value, -1, 1));
    }

    [Fact] public void InteriorTestReturnsZeroForConstantField()
    {
        for (int i = 0; i < 4; i++)
            Assert.Equal(0, Mc33VegaDecisions.InteriorTest(i, true, new double[8]));
    }

    [Fact] public void InvalidInputsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Mc33VegaDecisions.FaceTest(0, new double[7]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33VegaDecisions.FaceTest(6, new double[8]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33VegaDecisions.InteriorTest(4, false, new double[8]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33VegaDecisions.FaceTest(0, new double[] { double.NaN, 0, 0, 0, 0, 0, 0, 0 }));
    }
}
