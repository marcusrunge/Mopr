namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Radiological standard planes defined solely by DICOM LPS patient axes.</summary>
public static class MprStandardPlanes
{
    /// <summary>Axial: image right is patient left (+LPS X); image down is posterior (+LPS Y); normal is superior (+LPS Z).</summary>
    public static MprPlane Axial(Vector3D centre, double pixelSpacingX, double pixelSpacingY, int width, int height) =>
        Create(centre, new(1, 0, 0), new(0, 1, 0), pixelSpacingX, pixelSpacingY, width, height);

    /// <summary>Coronal: image right is patient left (+LPS X); image down is inferior (-LPS Z); normal is posterior (+LPS Y).</summary>
    public static MprPlane Coronal(Vector3D centre, double pixelSpacingX, double pixelSpacingY, int width, int height) =>
        Create(centre, new(1, 0, 0), new(0, 0, -1), pixelSpacingX, pixelSpacingY, width, height);

    /// <summary>Sagittal: image right is posterior (+LPS Y); image down is inferior (-LPS Z); normal is patient right (-LPS X).</summary>
    public static MprPlane Sagittal(Vector3D centre, double pixelSpacingX, double pixelSpacingY, int width, int height) =>
        Create(centre, new(0, 1, 0), new(0, 0, -1), pixelSpacingX, pixelSpacingY, width, height);

    private static MprPlane Create(Vector3D centre, Vector3D horizontal, Vector3D vertical, double pixelSpacingX, double pixelSpacingY, int width, int height)
    {
        if (!centre.IsFinite) throw new ArgumentException("Plane centre must be finite.", nameof(centre));
        if (!double.IsFinite(pixelSpacingX) || pixelSpacingX <= 0) throw new ArgumentOutOfRangeException(nameof(pixelSpacingX));
        if (!double.IsFinite(pixelSpacingY) || pixelSpacingY <= 0) throw new ArgumentOutOfRangeException(nameof(pixelSpacingY));
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));

        // The specified patient point is the geometric centre, including even-sized output grids.
        var origin = centre - ((width - 1d) * 0.5 * pixelSpacingX) * horizontal - ((height - 1d) * 0.5 * pixelSpacingY) * vertical;
        return new MprPlane(origin, horizontal, vertical, pixelSpacingX, pixelSpacingY, width, height);
    }
}
