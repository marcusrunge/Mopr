namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>A pixel-centre sampled plane in DICOM LPS patient millimetres.</summary>
public sealed class MprPlane
{
    private const double OrthogonalityTolerance = 1e-8;
    public Vector3D Origin { get; }
    public Vector3D Horizontal { get; }
    public Vector3D Vertical { get; }
    public Vector3D Normal { get; }
    public double PixelSpacingX { get; }
    public double PixelSpacingY { get; }
    public int Width { get; }
    public int Height { get; }

    public MprPlane(Vector3D origin, Vector3D horizontal, Vector3D vertical, double pixelSpacingX, double pixelSpacingY, int width, int height)
    {
        if (!origin.IsFinite) throw new ArgumentException("Plane origin must be finite.", nameof(origin));
        if (!horizontal.IsFinite || Math.Abs(horizontal.Length - 1) > OrthogonalityTolerance) throw new ArgumentException("Horizontal direction must be finite and unit length.", nameof(horizontal));
        if (!vertical.IsFinite || Math.Abs(vertical.Length - 1) > OrthogonalityTolerance) throw new ArgumentException("Vertical direction must be finite and unit length.", nameof(vertical));
        if (Math.Abs(horizontal.Dot(vertical)) > OrthogonalityTolerance) throw new ArgumentException("Plane directions must be orthogonal.", nameof(vertical));
        if (!double.IsFinite(pixelSpacingX) || pixelSpacingX <= 0) throw new ArgumentOutOfRangeException(nameof(pixelSpacingX));
        if (!double.IsFinite(pixelSpacingY) || pixelSpacingY <= 0) throw new ArgumentOutOfRangeException(nameof(pixelSpacingY));
        if (width <= 0 || height <= 0 || (long)width * height > Array.MaxLength) throw new ArgumentOutOfRangeException(nameof(width), "Output pixel count must fit a managed array.");

        // Validate the last pixel before accepting a plane so subsequent reconstruction cannot overflow geometrically.
        var last = origin + ((width - 1d) * pixelSpacingX) * horizontal + ((height - 1d) * pixelSpacingY) * vertical;
        if (!last.IsFinite || !double.IsFinite((width - 1d) * pixelSpacingX) || !double.IsFinite((height - 1d) * pixelSpacingY))
            throw new ArgumentOutOfRangeException(nameof(pixelSpacingX), "Plane extent exceeds finite patient coordinates.");

        Origin = origin; Horizontal = horizontal; Vertical = vertical; Normal = horizontal.Cross(vertical);
        PixelSpacingX = pixelSpacingX; PixelSpacingY = pixelSpacingY; Width = width; Height = height;
    }

    /// <summary>Returns the LPS patient position of the centre of the specified output pixel.</summary>
    public Vector3D PatientPosition(int u, int v)
    {
        if ((uint)u >= (uint)Width || (uint)v >= (uint)Height) throw new ArgumentOutOfRangeException(nameof(u), "Pixel index is outside the plane.");
        var position = Origin + (u * PixelSpacingX) * Horizontal + (v * PixelSpacingY) * Vertical;
        if (!position.IsFinite) throw new OverflowException("Patient position calculation overflowed.");
        return position;
    }
}
