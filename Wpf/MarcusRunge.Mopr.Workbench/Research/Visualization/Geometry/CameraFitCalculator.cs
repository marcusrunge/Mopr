using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;

public readonly record struct CameraFit(Vector3D Position, Vector3D LookDirection, Vector3D UpDirection, double NearPlaneDistance, double FarPlaneDistance);

/// <summary>Calculates a perspective camera pose for local RAS bounds without changing geometry scale.</summary>
public static class CameraFitCalculator
{
    public static CameraFit? Fit(RenderingMeshData mesh, double viewportAspectRatio, double fieldOfViewDegrees = 45, double safetyMargin = 1.15)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        return Fit(mesh.HasBounds, mesh.BoundsMinimum, mesh.BoundsMaximum, mesh.RenderingOrigin, viewportAspectRatio, fieldOfViewDegrees, safetyMargin);
    }

    public static CameraFit? Fit(Vector3D boundsMinimum, Vector3D boundsMaximum, Vector3D renderingOrigin,
        double viewportAspectRatio, double fieldOfViewDegrees = 45, double safetyMargin = 1.15)
        => Fit(true, boundsMinimum, boundsMaximum, renderingOrigin, viewportAspectRatio, fieldOfViewDegrees, safetyMargin);

    private static CameraFit? Fit(bool hasBounds, Vector3D boundsMinimum, Vector3D boundsMaximum, Vector3D renderingOrigin,
        double viewportAspectRatio, double fieldOfViewDegrees, double safetyMargin)
    {
        if (!double.IsFinite(viewportAspectRatio) || viewportAspectRatio <= 0) throw new ArgumentOutOfRangeException(nameof(viewportAspectRatio));
        if (!double.IsFinite(fieldOfViewDegrees) || fieldOfViewDegrees <= 0 || fieldOfViewDegrees >= 180)
            throw new ArgumentOutOfRangeException(nameof(fieldOfViewDegrees));
        if (!double.IsFinite(safetyMargin) || safetyMargin < 1) throw new ArgumentOutOfRangeException(nameof(safetyMargin));
        if (!hasBounds) return null;
        if (!boundsMinimum.IsFinite || !boundsMaximum.IsFinite || !renderingOrigin.IsFinite ||
            boundsMinimum.X > boundsMaximum.X || boundsMinimum.Y > boundsMaximum.Y || boundsMinimum.Z > boundsMaximum.Z)
            throw new ArgumentException("Camera bounds must be finite and ordered.", nameof(boundsMinimum));

        var min = boundsMinimum - renderingOrigin;
        var max = boundsMaximum - renderingOrigin;
        var center = new Vector3D(min.X * 0.5 + max.X * 0.5, min.Y * 0.5 + max.Y * 0.5, min.Z * 0.5 + max.Z * 0.5);
        var radius = 0.5 * (max - min).Length;
        if (!center.IsFinite || !double.IsFinite(radius) || radius <= 0) return null;

        double verticalHalfAngle = fieldOfViewDegrees * Math.PI / 360;
        double horizontalHalfAngle = Math.Atan(Math.Tan(verticalHalfAngle) * viewportAspectRatio);
        double limitingHalfAngle = Math.Min(verticalHalfAngle, horizontalHalfAngle);
        double distance = radius / Math.Sin(limitingHalfAngle) * safetyMargin;
        Vector3D viewDirection = new(0, 1, -0.35);
        viewDirection = viewDirection.Unit();
        Vector3D position = center - distance * viewDirection;
        double near = Math.Max(radius / 1000, 0.01);
        double far = Math.Max(distance + radius * 2, near + 1);
        if (!position.IsFinite || !double.IsFinite(distance) || !double.IsFinite(near) || !double.IsFinite(far))
            throw new InvalidOperationException("Camera fit exceeds finite double-precision coordinates.");
        return new CameraFit(position, viewDirection, new(0, 0, 1), near, far);
    }
}
