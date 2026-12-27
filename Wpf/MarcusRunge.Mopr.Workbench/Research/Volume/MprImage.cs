namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>A row-major double-precision MPR image; the X pixel coordinate varies fastest.</summary>
public sealed class MprImage
{
    private readonly double[] pixels;
    public MprPlane Plane { get; }
    public int Width => Plane.Width;
    public int Height => Plane.Height;
    public ReadOnlyMemory<double> Pixels => pixels;

    internal MprImage(MprPlane plane, double[] pixels)
    {
        Plane = plane ?? throw new ArgumentNullException(nameof(plane));
        ArgumentNullException.ThrowIfNull(pixels);
        if (pixels.Length != (long)plane.Width * plane.Height) throw new ArgumentException("Pixel buffer size does not match the plane.", nameof(pixels));
        this.pixels = pixels;
    }

    public double this[int x, int y]
    {
        get
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) throw new ArgumentOutOfRangeException(nameof(x), "Pixel index is outside the image.");
            return pixels[y * Width + x];
        }
    }
}
