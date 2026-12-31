using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Volume;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Test;

public sealed class CameraNavigationCalculatorTests
{
    private static readonly Vector3D Minimum = new(-10, -6, -3);
    private static readonly Vector3D Maximum = new(10, 6, 3);
    private static readonly Vector3D Origin = default;

    private static CameraFit CreateFit(double aspect = 1.5, Vector3D? lookDirection = null, Vector3D? upDirection = null) =>
        CameraNavigationCalculator.CreateFit(Minimum, Maximum, Origin, aspect, 45,
            lookDirection ?? CameraNavigationCalculator.CanonicalLookDirection,
            upDirection ?? CameraNavigationCalculator.WorldUp);

    private static CameraState CreateState(CameraFit fit, double aspect = 1.5) =>
        new(fit.Position, fit.Target, fit.UpDirection, fit.NearPlaneDistance, fit.FarPlaneDistance, 45, aspect);

    [Fact]
    public void OrbitPreservesDistanceAndTargetWithoutRollAcrossRepeatedRevolutions()
    {
        var initial = CreateState(CreateFit());
        var state = initial;
        for (int i = 0; i < 1_440; i++) state = CameraNavigationCalculator.Orbit(state, 2, 0.25);

        Assert.Equal(initial.Distance, state.Distance, 8);
        Assert.Equal(initial.Target, state.Target);
        Assert.True(CameraNavigationCalculator.IsValid(state));
        Assert.True(state.UpDirection.Dot(CameraNavigationCalculator.WorldUp) > 0);
        Assert.True(state.LookDirection.Unit().Cross(state.UpDirection).Length > 0.01);
    }

    [Theory]
    [InlineData(-10_000)]
    [InlineData(10_000)]
    public void OrbitRemainsValidNearBothPoles(double verticalDrag)
    {
        var state = CreateState(CreateFit());
        var orbited = CameraNavigationCalculator.Orbit(state, 0, verticalDrag);

        Assert.True(CameraNavigationCalculator.IsValid(orbited));
        Assert.Equal(state.Distance, orbited.Distance, 8);
        Assert.Equal(state.Target, orbited.Target);
        Assert.True(orbited.LookDirection.Unit().Cross(orbited.UpDirection).Length > 0.008);
    }

    [Fact]
    public void PanMovesTargetInCameraPlaneAndPreservesOrientationAndDistance()
    {
        var state = CreateState(CreateFit());
        const double width = 1200;
        const double height = 800;
        const double deltaX = 35;
        const double deltaY = -18;
        var forward = state.LookDirection.Unit();
        var right = forward.Cross(state.UpDirection).Unit();
        var screenUp = right.Cross(forward).Unit();
        double unitsPerPixel = 2 * state.Distance * Math.Tan(state.FieldOfView * Math.PI / 360) / height;
        var expectedDelta = unitsPerPixel * (-deltaX * right + deltaY * screenUp);

        var panned = CameraNavigationCalculator.Pan(state, deltaX, deltaY, width, height);

        AssertVectorClose(expectedDelta, panned.Target - state.Target, 1e-10);
        AssertVectorClose(expectedDelta, panned.Position - state.Position, 1e-10);
        Assert.Equal(state.LookDirection, panned.LookDirection);
        Assert.Equal(state.UpDirection, panned.UpDirection);
        Assert.Equal(state.Distance, panned.Distance, 8);
    }

    [Fact]
    public void PanScaleTracksZoomDistanceRatherThanFixedWorldUnits()
    {
        var state = CreateState(CreateFit());
        var zoomed = CameraNavigationCalculator.Zoom(state, 120 * 6, CameraNavigationCalculator.GetModelRadius(Minimum, Maximum));
        var panAtCurrentZoom = CameraNavigationCalculator.Pan(state, 0, 10, 1200, 800);
        var panAtCloseZoom = CameraNavigationCalculator.Pan(zoomed, 0, 10, 1200, 800);

        Assert.True((panAtCurrentZoom.Target - state.Target).Length > (panAtCloseZoom.Target - zoomed.Target).Length);
    }

    [Fact]
    public void ZoomKeepsTargetOrientationAndDistanceWithinModelDerivedLimits()
    {
        var state = CreateState(CreateFit());
        double radius = CameraNavigationCalculator.GetModelRadius(Minimum, Maximum);
        var limits = CameraNavigationCalculator.GetDistanceLimits(radius);

        var nearest = CameraNavigationCalculator.Zoom(state, 1_000_000, radius);
        var farthest = CameraNavigationCalculator.Zoom(state, -1_000_000, radius);

        Assert.Equal(limits.Minimum, nearest.Distance, 10);
        Assert.Equal(limits.Maximum, farthest.Distance, 8);
        Assert.Equal(state.Target, nearest.Target);
        Assert.Equal(state.Target, farthest.Target);
        Assert.True(state.LookDirection.Unit().Dot(nearest.LookDirection.Unit()) > 1 - 1e-12);
        Assert.True(state.LookDirection.Unit().Dot(farthest.LookDirection.Unit()) > 1 - 1e-12);
        Assert.True(CameraNavigationCalculator.IsValid(nearest));
        Assert.True(CameraNavigationCalculator.IsValid(farthest));
    }

    [Fact]
    public void FitPreservesViewDirectionAndFramesEveryBoundsCorner()
    {
        var lookDirection = new Vector3D(0.4, 0.7, -0.5).Unit();
        var fit = CameraNavigationCalculator.CreateFit(Minimum, Maximum, Origin, 0.72, 45, lookDirection,
            new Vector3D(0, 0, 1));
        var right = fit.LookDirection.Cross(fit.UpDirection).Unit();
        var screenUp = right.Cross(fit.LookDirection).Unit();
        double verticalTangent = Math.Tan(45 * Math.PI / 360);
        double horizontalTangent = verticalTangent * 0.72;

        Assert.Equal(lookDirection, fit.LookDirection);
        Assert.Equal(default, fit.Target);
        for (int x = 0; x < 2; x++)
        for (int y = 0; y < 2; y++)
        for (int z = 0; z < 2; z++)
        {
            var corner = new Vector3D(x == 0 ? Minimum.X : Maximum.X,
                y == 0 ? Minimum.Y : Maximum.Y, z == 0 ? Minimum.Z : Maximum.Z);
            var fromCamera = corner - fit.Position;
            double depth = fromCamera.Dot(fit.LookDirection);
            Assert.True(depth > fit.NearPlaneDistance);
            Assert.True(Math.Abs(fromCamera.Dot(right)) <= depth * horizontalTangent);
            Assert.True(Math.Abs(fromCamera.Dot(screenUp)) <= depth * verticalTangent);
            Assert.True(depth < fit.FarPlaneDistance);
        }
    }

    [Fact]
    public void FitUsesRenderingLocalCenterForTranslatedAnisotropicBounds()
    {
        var minimum = new Vector3D(120, -85, 42);
        var maximum = new Vector3D(136, -63, 72);
        var origin = new Vector3D(128, -74, 57);
        var fit = CameraNavigationCalculator.CreateFit(minimum, maximum, origin, 1.7, 45,
            CameraNavigationCalculator.CanonicalLookDirection, CameraNavigationCalculator.WorldUp);

        Assert.Equal(default, fit.Target);
        Assert.Equal(16, maximum.X - minimum.X);
        Assert.Equal(22, maximum.Y - minimum.Y);
        Assert.Equal(30, maximum.Z - minimum.Z);
        Assert.True(CameraNavigationCalculator.IsValid(CreateState(fit, 1.7)));
    }

    [Theory]
    [InlineData("Anterior", 0, 1, 0, 0, 0, 1, -1, 0, 0)]
    [InlineData("Posterior", 0, -1, 0, 0, 0, 1, 1, 0, 0)]
    [InlineData("Left", -1, 0, 0, 0, 0, 1, 0, -1, 0)]
    [InlineData("Right", 1, 0, 0, 0, 0, 1, 0, 1, 0)]
    [InlineData("Superior", 0, 0, 1, 0, 1, 0, 1, 0, 0)]
    [InlineData("Inferior", 0, 0, -1, 0, 1, 0, -1, 0, 0)]
    public void AnatomicalViewsHaveExplicitRasDirectionsAndStableScreenAxes(string name,
        double cameraX, double cameraY, double cameraZ, double upX, double upY, double upZ,
        double rightX, double rightY, double rightZ)
    {
        var fit = CameraNavigationCalculator.CreateStandardView(Minimum, Maximum, Origin, 1.5, 45,
            new(cameraX, cameraY, cameraZ), new(upX, upY, upZ));
        var expectedLook = new Vector3D(-cameraX, -cameraY, -cameraZ);
        var expectedUp = new Vector3D(upX, upY, upZ);
        var actualRight = fit.LookDirection.Cross(fit.UpDirection).Unit();

        Assert.Equal(expectedLook, fit.LookDirection);
        Assert.Equal(expectedUp, fit.UpDirection);
        Assert.Equal(new Vector3D(rightX, rightY, rightZ), actualRight);
        Assert.True(CameraNavigationCalculator.IsValid(CreateState(fit)), $"{name} camera basis must be valid.");
    }

    [Fact]
    public void ExtremeFiniteBoundsProduceFiniteFitAndDistanceLimits()
    {
        var minimum = new Vector3D(-1e30, -2e30, -3e30);
        var maximum = new Vector3D(1e30, 2e30, 3e30);
        var fit = CameraNavigationCalculator.CreateFit(minimum, maximum, default, 2.0, 45,
            CameraNavigationCalculator.CanonicalLookDirection, CameraNavigationCalculator.WorldUp);

        Assert.True(CameraNavigationCalculator.IsValid(CreateState(fit, 2.0)));
        Assert.True(double.IsFinite(fit.Position.X));
        Assert.True(double.IsFinite(fit.FarPlaneDistance));
    }

    [Fact]
    public void TinyValidModelGetsPositiveScaleRelativeClippingAndZoomLimits()
    {
        var minimum = new Vector3D(-1e-20, -2e-20, -3e-20);
        var maximum = new Vector3D(1e-20, 2e-20, 3e-20);
        double radius = CameraNavigationCalculator.GetModelRadius(minimum, maximum);
        var fit = CameraNavigationCalculator.CreateFit(minimum, maximum, default, 1.5, 45,
            CameraNavigationCalculator.CanonicalLookDirection, CameraNavigationCalculator.WorldUp);
        var limits = CameraNavigationCalculator.GetDistanceLimits(radius);

        Assert.True(fit.NearPlaneDistance > 0);
        Assert.True(fit.NearPlaneDistance < (fit.Position - fit.Target).Length);
        Assert.True(fit.FarPlaneDistance > fit.NearPlaneDistance);
        Assert.True(limits.Minimum > 0);
        Assert.True(limits.Maximum > limits.Minimum);
    }

    [Fact]
    public void InvalidCameraStatesAndProjectionInputsAreRejected()
    {
        var valid = CreateState(CreateFit());
        var zeroLook = valid with { Target = valid.Position };
        var parallelUp = valid with { UpDirection = valid.LookDirection };

        Assert.False(CameraNavigationCalculator.IsValid(zeroLook));
        Assert.Throws<ArgumentException>(() => CameraNavigationCalculator.Orbit(zeroLook, 1, 1));
        Assert.False(CameraNavigationCalculator.IsValid(parallelUp));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraNavigationCalculator.Pan(valid, 1, 1, 0, 500));
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraNavigationCalculator.Zoom(valid, 1, 0));
        Assert.Throws<ArgumentException>(() => CameraNavigationCalculator.CreateFit(Minimum, Maximum, Origin, 1, 45,
            new Vector3D(0, 0, 1), new Vector3D(0, 0, 1)));
        Assert.Throws<ArgumentException>(() => CameraNavigationCalculator.GetModelRadius(Minimum, Minimum));
    }

    [Fact]
    public void ResetFitIsCanonicalAndIdempotent()
    {
        var first = CreateFit(lookDirection: CameraNavigationCalculator.CanonicalLookDirection,
            upDirection: CameraNavigationCalculator.WorldUp);
        var second = CreateFit(lookDirection: CameraNavigationCalculator.CanonicalLookDirection,
            upDirection: CameraNavigationCalculator.WorldUp);

        Assert.Equal(first, second);
        Assert.True(CameraNavigationCalculator.CanonicalLookDirection.Dot(first.LookDirection) > 1 - 1e-14);
        Assert.True(CameraNavigationCalculator.WorldUp.Dot(first.UpDirection) > 0);
    }

    private static void AssertVectorClose(Vector3D expected, Vector3D actual, double tolerance)
    {
        Assert.True((expected - actual).Length <= tolerance, $"Expected {expected}, got {actual}.");
    }
}
