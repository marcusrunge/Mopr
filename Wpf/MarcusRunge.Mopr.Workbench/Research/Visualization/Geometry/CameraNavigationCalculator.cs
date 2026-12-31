using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;

public readonly record struct CameraState(
    Vector3D Position,
    Vector3D Target,
    Vector3D UpDirection,
    double NearPlaneDistance,
    double FarPlaneDistance,
    double FieldOfView,
    double ViewportAspectRatio)
{
    public Vector3D LookDirection => Target - Position;
    public double Distance => LookDirection.Length;
}

public readonly record struct CameraDistanceLimits(double Minimum, double Maximum);

/// <summary>Performs camera-only navigation calculations in rendering-local RAS millimetres.</summary>
public static class CameraNavigationCalculator
{
    private const double MinimumElevationDegrees = -89.5;
    private const double MaximumElevationDegrees = 89.5;
    private const double ZoomLogStep = 0.11332868530700327;
    private const double OrbitRadiansPerPixel = Math.PI / 180 * 0.35;
    private const double MinimumNearPlane = double.Epsilon;
    private const double FitSafetyMargin = 1.15;

    public static Vector3D WorldUp => new(0, 0, 1);
    public static Vector3D CanonicalLookDirection => new Vector3D(0, 0.944, -0.33).Unit();

    public static bool IsValid(CameraState state)
    {
        if (!state.Position.IsFinite || !state.Target.IsFinite || !state.UpDirection.IsFinite ||
            !double.IsFinite(state.NearPlaneDistance) || state.NearPlaneDistance <= 0 ||
            !double.IsFinite(state.FarPlaneDistance) || state.FarPlaneDistance <= state.NearPlaneDistance ||
            !double.IsFinite(state.FieldOfView) || state.FieldOfView <= 0 || state.FieldOfView >= 180 ||
            !double.IsFinite(state.ViewportAspectRatio) || state.ViewportAspectRatio <= 0)
            return false;

        var lookDirection = state.LookDirection;
        double lookLength = lookDirection.Length;
        double upLength = state.UpDirection.Length;
        return double.IsFinite(lookLength) && lookLength > 0 &&
            double.IsFinite(upLength) && upLength > 0 &&
            lookDirection.Cross(state.UpDirection).Length > lookLength * upLength * 1e-8;
    }

    public static CameraState Validate(CameraState state)
    {
        if (!IsValid(state)) throw new ArgumentException("Camera state must be finite and have a valid orientation, distance, projection, and clipping range.", nameof(state));
        return state;
    }

    public static double GetModelRadius(Vector3D boundsMinimum, Vector3D boundsMaximum)
    {
        ValidateBounds(boundsMinimum, boundsMaximum);
        var halfSize = new Vector3D(
            (boundsMaximum.X - boundsMinimum.X) * 0.5,
            (boundsMaximum.Y - boundsMinimum.Y) * 0.5,
            (boundsMaximum.Z - boundsMinimum.Z) * 0.5);
        double radius = halfSize.Length;
        if (!double.IsFinite(radius) || radius <= 0) throw new ArgumentException("Camera navigation requires finite, non-degenerate model bounds.", nameof(boundsMinimum));
        return radius;
    }

    public static CameraDistanceLimits GetDistanceLimits(double modelRadius)
    {
        if (!double.IsFinite(modelRadius) || modelRadius <= 0) throw new ArgumentOutOfRangeException(nameof(modelRadius));
        double minimum = Math.Max(modelRadius * 0.02, double.Epsilon);
        double maximum = modelRadius * 100;
        if (!double.IsFinite(maximum) || maximum <= minimum) throw new ArgumentOutOfRangeException(nameof(modelRadius));
        return new(minimum, maximum);
    }

    public static CameraState Orbit(CameraState state, double deltaX, double deltaY)
    {
        Validate(state);
        if (!double.IsFinite(deltaX) || !double.IsFinite(deltaY)) throw new ArgumentOutOfRangeException(nameof(deltaX));

        var offset = state.Position - state.Target;
        double distance = state.Distance;
        double horizontalDistance = Math.Sqrt(offset.X * offset.X + offset.Y * offset.Y);
        double azimuth = horizontalDistance > 0 ? Math.Atan2(offset.Y, offset.X) : 0;
        double elevation = Math.Atan2(offset.Z, horizontalDistance);
        azimuth -= deltaX * OrbitRadiansPerPixel;
        elevation = Math.Clamp(elevation - deltaY * OrbitRadiansPerPixel,
            MinimumElevationDegrees * Math.PI / 180, MaximumElevationDegrees * Math.PI / 180);

        double horizontal = distance * Math.Cos(elevation);
        var position = state.Target + new Vector3D(horizontal * Math.Cos(azimuth), horizontal * Math.Sin(azimuth), distance * Math.Sin(elevation));
        var lookDirection = (state.Target - position).Unit();
        var up = ProjectUp(WorldUp, lookDirection);
        return Validate(state with { Position = position, UpDirection = up });
    }

    public static CameraState Pan(CameraState state, double deltaX, double deltaY, double viewportWidth, double viewportHeight)
    {
        Validate(state);
        if (!double.IsFinite(deltaX) || !double.IsFinite(deltaY)) throw new ArgumentOutOfRangeException(nameof(deltaX));
        if (!double.IsFinite(viewportWidth) || viewportWidth <= 0) throw new ArgumentOutOfRangeException(nameof(viewportWidth));
        if (!double.IsFinite(viewportHeight) || viewportHeight <= 0) throw new ArgumentOutOfRangeException(nameof(viewportHeight));

        var forward = state.LookDirection.Unit();
        var right = forward.Cross(state.UpDirection).Unit();
        var screenUp = right.Cross(forward).Unit();
        double verticalTangent = Math.Tan(state.FieldOfView * Math.PI / 360);
        double horizontalScale = 2 * state.Distance * verticalTangent * (viewportWidth / viewportHeight) / viewportWidth;
        double verticalScale = 2 * state.Distance * verticalTangent / viewportHeight;
        var translation = -deltaX * horizontalScale * right + deltaY * verticalScale * screenUp;
        if (!translation.IsFinite) throw new InvalidOperationException("Pan produced a non-finite camera translation.");
        return Validate(state with { Position = state.Position + translation, Target = state.Target + translation });
    }

    public static CameraState Zoom(CameraState state, double wheelDelta, double modelRadius)
    {
        Validate(state);
        if (!double.IsFinite(wheelDelta)) throw new ArgumentOutOfRangeException(nameof(wheelDelta));
        var limits = GetDistanceLimits(modelRadius);
        double nextDistance = Math.Clamp(state.Distance * Math.Exp(-wheelDelta / 120 * ZoomLogStep), limits.Minimum, limits.Maximum);
        var position = state.Target - state.LookDirection.Unit() * nextDistance;
        var clipping = GetClippingPlanes(nextDistance, modelRadius);
        return Validate(state with { Position = position, NearPlaneDistance = clipping.Near, FarPlaneDistance = clipping.Far });
    }

    public static CameraFit CreateFit(
        Vector3D boundsMinimum,
        Vector3D boundsMaximum,
        Vector3D renderingOrigin,
        double viewportAspectRatio,
        double fieldOfView,
        Vector3D lookDirection,
        Vector3D preferredUpDirection,
        double safetyMargin = FitSafetyMargin)
    {
        if (!renderingOrigin.IsFinite) throw new ArgumentException("Rendering origin must be finite.", nameof(renderingOrigin));
        if (!double.IsFinite(viewportAspectRatio) || viewportAspectRatio <= 0) throw new ArgumentOutOfRangeException(nameof(viewportAspectRatio));
        if (!double.IsFinite(fieldOfView) || fieldOfView <= 0 || fieldOfView >= 180) throw new ArgumentOutOfRangeException(nameof(fieldOfView));
        if (!double.IsFinite(safetyMargin) || safetyMargin < 1) throw new ArgumentOutOfRangeException(nameof(safetyMargin));

        double radius = GetModelRadius(boundsMinimum, boundsMaximum);
        var minimum = boundsMinimum - renderingOrigin;
        var maximum = boundsMaximum - renderingOrigin;
        var target = new Vector3D(
            minimum.X * 0.5 + maximum.X * 0.5,
            minimum.Y * 0.5 + maximum.Y * 0.5,
            minimum.Z * 0.5 + maximum.Z * 0.5);
        var forward = lookDirection.Unit();
        var up = ProjectUp(preferredUpDirection, forward);
        double verticalHalfAngle = fieldOfView * Math.PI / 360;
        double horizontalHalfAngle = Math.Atan(Math.Tan(verticalHalfAngle) * viewportAspectRatio);
        double distance = radius / Math.Sin(Math.Min(verticalHalfAngle, horizontalHalfAngle)) * safetyMargin;
        if (!target.IsFinite || !double.IsFinite(distance) || distance <= 0) throw new InvalidOperationException("Camera fit exceeds finite camera coordinates.");

        double near = Math.Max(radius * 0.001, MinimumNearPlane);
        double far = Math.Max(distance + 2 * radius, near * 2);
        var position = target - forward * distance;
        var fit = new CameraFit(position, forward, up, near, far) { Target = target };
        Validate(new CameraState(fit.Position, fit.Target, fit.UpDirection, fit.NearPlaneDistance, fit.FarPlaneDistance, fieldOfView, viewportAspectRatio));
        return fit;
    }

    public static CameraFit CreateStandardView(
        Vector3D boundsMinimum,
        Vector3D boundsMaximum,
        Vector3D renderingOrigin,
        double viewportAspectRatio,
        double fieldOfView,
        Vector3D cameraPositionDirection,
        Vector3D screenUpDirection)
        => CreateFit(boundsMinimum, boundsMaximum, renderingOrigin, viewportAspectRatio, fieldOfView,
            -1 * cameraPositionDirection, screenUpDirection);

    private static (double Near, double Far) GetClippingPlanes(double distance, double radius)
    {
        double near = Math.Max(radius * 0.001, MinimumNearPlane);
        double far = Math.Max(distance + 2 * radius, near * 2);
        if (!double.IsFinite(far)) throw new InvalidOperationException("Camera clipping range exceeds finite coordinates.");
        return (near, far);
    }

    private static Vector3D ProjectUp(Vector3D preferredUp, Vector3D forward)
    {
        double preferredUpLength = preferredUp.Length;
        if (!preferredUp.IsFinite || !double.IsFinite(preferredUpLength) || preferredUpLength <= 0)
            throw new ArgumentException("Preferred up direction must be finite and nonzero.", nameof(preferredUp));
        var projected = preferredUp - forward * preferredUp.Dot(forward);
        if (projected.Length <= preferredUpLength * 1e-8)
            throw new ArgumentException("Preferred up direction cannot be collinear with the camera direction.", nameof(preferredUp));
        return projected.Unit();
    }

    private static void ValidateBounds(Vector3D minimum, Vector3D maximum)
    {
        if (!minimum.IsFinite || !maximum.IsFinite || minimum.X > maximum.X || minimum.Y > maximum.Y || minimum.Z > maximum.Z)
            throw new ArgumentException("Camera bounds must be finite and ordered.", nameof(minimum));
    }
}
