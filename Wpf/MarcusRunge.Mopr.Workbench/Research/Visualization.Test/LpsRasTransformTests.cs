using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Test;

public sealed class LpsRasTransformTests
{
    [Fact]
    public void MapsEachPatientAxisAccordingToLpsToRasConvention()
    {
        Assert.Equal(new Vector3D(-1, 0, 0), LpsRasTransform.TransformPoint(new(1, 0, 0)));
        Assert.Equal(new Vector3D(0, -1, 0), LpsRasTransform.TransformPoint(new(0, 1, 0)));
        Assert.Equal(new Vector3D(0, 0, 1), LpsRasTransform.TransformPoint(new(0, 0, 1)));
        Assert.Equal(1, LpsRasTransform.Determinant);
    }

    [Fact]
    public void PreservesPhysicalDistanceAndHandedness()
    {
        var a = new Vector3D(13.25, -8.5, 142.75);
        var b = new Vector3D(-4.5, 17.25, 32.125);
        Assert.Equal((b - a).Length, (LpsRasTransform.TransformPoint(b) - LpsRasTransform.TransformPoint(a)).Length, 10);

        var edgeA = new Vector3D(4, 0, 0);
        var edgeB = new Vector3D(0, 6, 0);
        var transformedCross = LpsRasTransform.TransformPoint(edgeA).Cross(LpsRasTransform.TransformPoint(edgeB));
        Assert.Equal(edgeA.Cross(edgeB), transformedCross);
    }

    [Fact]
    public void AppliesSameProperRotationToNormals()
    {
        var normal = new Vector3D(1, 2, 3).Unit();
        var transformed = LpsRasTransform.TransformNormal(normal);
        Assert.Equal(new Vector3D(-normal.X, -normal.Y, normal.Z), transformed);
        Assert.Equal(1, transformed.Length, 12);
    }

    [Fact]
    public void RejectsNonFiniteInput()
    {
        Assert.Throws<ArgumentException>(() => LpsRasTransform.TransformPoint(new(double.NaN, 0, 0)));
        Assert.Throws<ArgumentException>(() => LpsRasTransform.TransformNormal(new(0, double.PositiveInfinity, 0)));
    }
}
