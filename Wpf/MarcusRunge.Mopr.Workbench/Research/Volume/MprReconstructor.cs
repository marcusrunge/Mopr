namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Reconstructs patient-space planes from scalar volumes without copying the source volume.</summary>
public static class MprReconstructor
{
    // Bound each double-precision image to 256 MiB independently of the CLR array limit.
    public const int MaximumOutputPixels = 32 * 1024 * 1024;

    public static MprImage Nearest(ScalarVolume volume, MprPlane plane, double background = 0, CancellationToken cancellationToken = default) =>
        Reconstruct(volume, plane, background, false, cancellationToken);

    public static MprImage Trilinear(ScalarVolume volume, MprPlane plane, double background = 0, CancellationToken cancellationToken = default) =>
        Reconstruct(volume, plane, background, true, cancellationToken);

    private static MprImage Reconstruct(ScalarVolume volume, MprPlane plane, double background, bool interpolate, CancellationToken cancellationToken) =>
        ReconstructCore(volume, plane, background, interpolate, cancellationToken, null);

    /// <summary>Internal observation seam for deterministic cancellation tests; not part of the public MPR API.</summary>
    internal static MprImage ReconstructWithRowObserver(ScalarVolume volume, MprPlane plane, bool interpolate, CancellationToken cancellationToken, Action<int> rowStarted) =>
        ReconstructCore(volume, plane, 0, interpolate, cancellationToken, rowStarted ?? throw new ArgumentNullException(nameof(rowStarted)));

    private static MprImage ReconstructCore(ScalarVolume volume, MprPlane plane, double background, bool interpolate, CancellationToken cancellationToken, Action<int>? rowStarted)
    {
        ArgumentNullException.ThrowIfNull(volume);
        ArgumentNullException.ThrowIfNull(plane);
        if (!double.IsFinite(background)) throw new ArgumentOutOfRangeException(nameof(background));
        long count = (long)plane.Width * plane.Height;
        if (count > MaximumOutputPixels) throw new ArgumentOutOfRangeException(nameof(plane), "MPR output exceeds the 256 MiB image limit.");
        cancellationToken.ThrowIfCancellationRequested();
        var pixels = new double[(int)count];

        // Step along each patient-space row rather than repeatedly evaluating pixel-coordinate transforms.
        var horizontalStep = plane.PixelSpacingX * plane.Horizontal;
        var verticalStep = plane.PixelSpacingY * plane.Vertical;
        for (int y = 0; y < plane.Height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // The optional observer is internal and allows tests to cancel after a completed row.
            rowStarted?.Invoke(y);
            var rowOrigin = plane.Origin + (y * verticalStep);
            for (int x = 0; x < plane.Width; x++)
            {
                // Check inside the pixel loop so a long single-row reconstruction can also be cancelled.
                if ((x & 255) == 0) cancellationToken.ThrowIfCancellationRequested();
                var patient = rowOrigin + x * horizontalStep;
                if (!patient.IsFinite) throw new OverflowException("Reconstructed patient position is not finite.");
                var voxel = volume.Geometry.ToVoxel(patient);
                pixels[y * plane.Width + x] = interpolate ? VolumeSampler.Trilinear(volume, voxel, background) : VolumeSampler.Nearest(volume, voxel, background);
            }
        }
        return new MprImage(plane, pixels);
    }
}
