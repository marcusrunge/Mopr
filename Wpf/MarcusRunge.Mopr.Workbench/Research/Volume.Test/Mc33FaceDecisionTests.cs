using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33FaceDecisionTests
{
    [Fact] public void PositiveSaddleConnectsPositiveCorners()
    {
        Assert.True(Mc33FaceDecision.ConnectPositiveCorners([4, -1, 4, -1], 0));
        Assert.True(Mc33FaceDecision.ConnectPositiveCorners([-1, 4, -1, 4], 0));
    }

    [Fact] public void NegativeSaddleSeparatesPositiveCorners()
    {
        Assert.False(Mc33FaceDecision.ConnectPositiveCorners([1, -4, 1, -4], 0));
        Assert.False(Mc33FaceDecision.ConnectPositiveCorners([-4, 1, -4, 1], 0));
    }

    [Fact] public void RotationAndReversalPreserveConnectivity()
    {
        short[] face = [4, -2, 3, -1];
        bool expected = Mc33FaceDecision.ConnectPositiveCorners(face, 0);
        Assert.Equal(expected, Mc33FaceDecision.ConnectPositiveCorners([face[1], face[2], face[3], face[0]], 0));
        Assert.Equal(expected, Mc33FaceDecision.ConnectPositiveCorners([face[0], face[3], face[2], face[1]], 0));
    }

    [Fact] public void ExactSaddleTieUsesDeterministicPositiveConnection()
    {
        Assert.True(Mc33FaceDecision.ConnectPositiveCorners([1, -1, 1, -1], 0));
        Assert.True(Mc33FaceDecision.ConnectPositiveCorners([-1, 1, -1, 1], 0));
    }

    [Fact] public void LargeFiniteIsoDoesNotOverflowTheDecision()
    {
        Assert.Throws<ArgumentException>(() => Mc33FaceDecision.ConnectPositiveCorners([0, 1, 0, 1], -double.MaxValue));
        Assert.True(Mc33FaceDecision.ConnectPositiveCorners([101, 99, 101, 99], 100));
    }

    [Fact] public void InvalidFacesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Mc33FaceDecision.ConnectPositiveCorners([1, -1, 1], 0));
        Assert.Throws<ArgumentException>(() => Mc33FaceDecision.ConnectPositiveCorners([1, 1, -1, -1], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Mc33FaceDecision.ConnectPositiveCorners([1, -1, 1, -1], double.NaN));
    }
}
