using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;

public readonly record struct CameraFit(Vector3D Position, Vector3D LookDirection, Vector3D UpDirection, double NearPlaneDistance, double FarPlaneDistance)
{
    public Vector3D Target { get; init; }
}

/// <summary>Calculates a perspective camera pose for local RAS bounds without changing geometry scale.</summary>
public static class CameraFitCalculator
{
    public static CameraFit? Fit(RenderingMeshData mesh, double viewportAspectRatio, double fieldOfViewDegrees = 45, double safetyMargin = 1.15)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        return Fit(mesh.HasBounds, mesh.BoundsMinimum, mesh.BoundsMaximum, mesh.RenderingOrigin, viewportAspectRatio,
            fieldOfViewDegrees, safetyMargin, CameraNavigationCalculator.CanonicalLookDirection, CameraNavigationCalculator.WorldUp);
    }

    public static CameraFit? Fit(RenderingMeshData mesh, double viewportAspectRatio, double fieldOfViewDegrees,
        Vector3D lookDirection, Vector3D upDirection, double safetyMargin = 1.15)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        return Fit(mesh.HasBounds, mesh.BoundsMinimum, mesh.BoundsMaximum, mesh.RenderingOrigin, viewportAspectRatio,
            fieldOfViewDegrees, safetyMargin, lookDirection, upDirection);
    }

    public static CameraFit? Fit(Vector3D boundsMinimum, Vector3D boundsMaximum, Vector3D renderingOrigin,
        double viewportAspectRatio, double fieldOfViewDegrees = 45, double safetyMargin = 1.15)
        => Fit(true, boundsMinimum, boundsMaximum, renderingOrigin, viewportAspectRatio, fieldOfViewDegrees,
            safetyMargin, CameraNavigationCalculator.CanonicalLookDirection, CameraNavigationCalculator.WorldUp);

    public static CameraFit? Fit(Vector3D boundsMinimum, Vector3D boundsMaximum, Vector3D renderingOrigin,
        double viewportAspectRatio, double fieldOfViewDegrees, Vector3D lookDirection, Vector3D upDirection,
        double safetyMargin = 1.15)
        => Fit(true, boundsMinimum, boundsMaximum, renderingOrigin, viewportAspectRatio, fieldOfViewDegrees,
            safetyMargin, lookDirection, upDirection);

    private static CameraFit? Fit(bool hasBounds, Vector3D boundsMinimum, Vector3D boundsMaximum, Vector3D renderingOrigin,
        double viewportAspectRatio, double fieldOfViewDegrees, double safetyMargin, Vector3D lookDirection, Vector3D upDirection)
    {
        if (!double.IsFinite(viewportAspectRatio) || viewportAspectRatio <= 0) throw new ArgumentOutOfRangeException(nameof(viewportAspectRatio));
        if (!double.IsFinite(fieldOfViewDegrees) || fieldOfViewDegrees <= 0 || fieldOfViewDegrees >= 180)
            throw new ArgumentOutOfRangeException(nameof(fieldOfViewDegrees));
        if (!double.IsFinite(safetyMargin) || safetyMargin < 1) throw new ArgumentOutOfRangeException(nameof(safetyMargin));
        if (!hasBounds) return null;
        return CameraNavigationCalculator.CreateFit(boundsMinimum, boundsMaximum, renderingOrigin,
            viewportAspectRatio, fieldOfViewDegrees, lookDirection, upDirection, safetyMargin);
    }
}
