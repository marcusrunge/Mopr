using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Test;

public sealed class CameraFitCalculatorTests
{
    [Fact]
    public void FitsTranslatedBoundsInLocalCoordinatesWithProjectedSuperiorUpAndValidClipping()
    {
        var origin = new Vector3D(-120, 80, 42);
        var minimum = new Vector3D(-135, 68, 34);
        var maximum = new Vector3D(-105, 92, 50);
        var fit = CameraFitCalculator.Fit(minimum, maximum, origin, 1.7);

        Assert.NotNull(fit);
        Assert.True(fit.Value.UpDirection.Dot(new Vector3D(0, 0, 1)) > 0);
        Assert.True(Math.Abs(fit.Value.LookDirection.Dot(fit.Value.UpDirection)) < 1e-12);
        Assert.True(fit.Value.NearPlaneDistance > 0);
        Assert.True(fit.Value.FarPlaneDistance > fit.Value.NearPlaneDistance);
        var center = new Vector3D(0, 0, 0);
        var rayToCenter = center - fit.Value.Position;
        Assert.True(rayToCenter.Dot(fit.Value.LookDirection) > 0);
        Assert.True(rayToCenter.Unit().Dot(fit.Value.LookDirection.Unit()) > 1 - 1e-14);
    }

    [Fact]
    public void ConsidersViewportAspectRatioAndSafetyMargin()
    {
        var minimum = new Vector3D(-10, -5, -2);
        var maximum = new Vector3D(10, 5, 2);
        var portrait = CameraFitCalculator.Fit(minimum, maximum, default, 0.6)!.Value;
        var landscape = CameraFitCalculator.Fit(minimum, maximum, default, 2.0)!.Value;
        Assert.True((portrait.Position - new Vector3D(0, 0, 0)).Length > (landscape.Position - new Vector3D(0, 0, 0)).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraFitCalculator.Fit(minimum, maximum, default, 0));
    }
}
