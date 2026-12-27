namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Reconstructs a research-only scalar volume from validated geometry and explicitly supplied signed 16-bit samples.</summary>
public static class DicomVolumeReconstructor
{
    /// <summary>
    /// Copies samples in DICOM row-major order without applying rescale slope, intercept, modality LUT, or HU interpretation.
    /// The provider receives the original input-frame index, not the spatially sorted slice index.
    /// </summary>
    public static ScalarVolume Reconstruct(ValidatedDicomStack stack, Func<int, CancellationToken, ReadOnlyMemory<short>> frameSamples,
        long maxVoxelBytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stack);
        ArgumentNullException.ThrowIfNull(frameSamples);
        if (maxVoxelBytes <= 0) throw new ArgumentOutOfRangeException(nameof(maxVoxelBytes));
        cancellationToken.ThrowIfCancellationRequested();
        if (stack.Width <= 0 || stack.Height <= 0 || stack.Depth < 2 || stack.Geometry is null)
            throw new ArgumentException("The validated stack has invalid dimensions or geometry.", nameof(stack));
        long plane = checked((long)stack.Width * stack.Height);
        long count = checked(plane * stack.Depth);
        long bytes = checked(count * sizeof(short));
        if (bytes > maxVoxelBytes || count > Array.MaxLength)
            throw new ArgumentOutOfRangeException(nameof(maxVoxelBytes), "The volume exceeds the configured memory limit or managed array limit.");
        if (stack.SortedFrameIndices.Distinct().Count() != stack.Depth || stack.SortedFrameIndices.Any(i => i < 0 || i >= stack.Depth))
            throw new ArgumentException("The sorted frame indices are not a valid permutation.", nameof(stack));

        var volume = new ScalarVolume(stack.Width, stack.Height, stack.Depth, stack.Geometry);
        for (int k = 0; k < stack.Depth; k++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = frameSamples(stack.SortedFrameIndices[k], cancellationToken);
            if (source.Length != plane) throw new ArgumentException("A frame has an unexpected number of samples.", nameof(frameSamples));
            var samples = source.Span;
            for (int j = 0; j < stack.Height; j++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (int i = 0; i < stack.Width; i++) volume[i, j, k] = samples[j * stack.Width + i];
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return volume;
    }
}
