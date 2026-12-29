using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Volume.Test;

public sealed class Mc33TrilinearFieldTests
{
    [Fact] public void InterpolationReproducesAllEightCorners()
    {
        short[] values = [-100, 20, 90, -50, 70, -80, 110, 30];
        var field = new Mc33TrilinearField(values, 5);
        for (int corner = 0; corner < 8; corner++)
        {
            var (x, y, z) = Mc33CellTopology.Corner(corner);
            Assert.InRange(Math.Abs(field.Evaluate(x, y, z) - (values[corner] - 5.0) / 105.0), 0, 1e-12);
        }
    }

    [Fact] public void LinearFieldHasConstantGradient()
    {
        // F(x,y,z) = 2x + 3y + 4z - 5, sampled in canonical corner order.
        short[] values = [-5, -3, 0, -2, -1, 1, 4, 2];
        var field = new Mc33TrilinearField(values, 0);
        Assert.InRange(Math.Abs(field.Evaluate(0.5, 0.5, 0.5) - (-0.5 / 5)), 0, 1e-12);
        var gradient = field.Gradient(0.2, 0.7, 0.4);
        Assert.InRange(Math.Abs(gradient.X - 2.0 / 5), 0, 1e-12);
        Assert.InRange(Math.Abs(gradient.Y - 3.0 / 5), 0, 1e-12);
        Assert.InRange(Math.Abs(gradient.Z - 4.0 / 5), 0, 1e-12);
    }

    [Fact] public void GradientMatchesFiniteDifferencesForMixedTerms()
    {
        var field = new Mc33TrilinearField([-100, 20, 90, -50, 70, -80, 110, 30], 0);
        const double step = 1e-6;
        var gradient = field.Gradient(0.3, 0.4, 0.6);
        double dx = (field.Evaluate(0.3 + step, 0.4, 0.6) - field.Evaluate(0.3 - step, 0.4, 0.6)) / (2 * step);
        double dy = (field.Evaluate(0.3, 0.4 + step, 0.6) - field.Evaluate(0.3, 0.4 - step, 0.6)) / (2 * step);
        double dz = (field.Evaluate(0.3, 0.4, 0.6 + step) - field.Evaluate(0.3, 0.4, 0.6 - step)) / (2 * step);
        Assert.InRange(Math.Abs(dx - gradient.X), 0, 1e-8);
        Assert.InRange(Math.Abs(dy - gradient.Y), 0, 1e-8);
        Assert.InRange(Math.Abs(dz - gradient.Z), 0, 1e-8);
    }

    [Fact] public void ExtremeFiniteIsoRemainsFinite()
    {
        var field = new Mc33TrilinearField([short.MinValue, short.MaxValue, 0, 1, -1, 2, -2, 3], double.MaxValue);
        Assert.True(double.IsFinite(field.Evaluate(0.5, 0.5, 0.5)));
        Assert.True(field.Gradient(0.5, 0.5, 0.5).IsFinite);
    }

    [Fact] public void InvalidInputsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new Mc33TrilinearField([1, 2], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Mc33TrilinearField(new short[8], double.NaN));
        var field = new Mc33TrilinearField(new short[8], 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => field.Evaluate(-0.1, 0.5, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.Gradient(0.5, double.PositiveInfinity, 0.5));
    }
}
