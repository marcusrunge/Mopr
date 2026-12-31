using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;

/// <summary>Transforms DICOM-LPS patient millimetres into right-anterior-superior rendering coordinates.</summary>
public static class LpsRasTransform
{
    public const double Determinant = 1;

    public static Vector3D TransformPoint(Vector3D lps)
    {
        if (!lps.IsFinite) throw new ArgumentException("Coordinates must be finite.", nameof(lps));
        return new(-lps.X, -lps.Y, lps.Z);
    }

    public static Vector3D TransformNormal(Vector3D lpsNormal)
    {
        if (!lpsNormal.IsFinite) throw new ArgumentException("Normal must be finite.", nameof(lpsNormal));
        return new(-lpsNormal.X, -lpsNormal.Y, lpsNormal.Z);
    }
}
