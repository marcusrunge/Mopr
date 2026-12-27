using FellowOakDicom;

namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Research-only extraction of geometry from classic and enhanced DICOM datasets; never reads pixel data.</summary>
public static class DicomFrameGeometryExtractor
{
    public static IReadOnlyList<DicomFrameGeometry> Extract(DicomDataset dataset, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        cancellationToken.ThrowIfCancellationRequested();
        string series = RequiredString(dataset, DicomTag.SeriesInstanceUID);
        string reference = RequiredString(dataset, DicomTag.FrameOfReferenceUID);
        int rows = dataset.GetSingleValue<ushort>(DicomTag.Rows);
        int columns = dataset.GetSingleValue<ushort>(DicomTag.Columns);
        int count = dataset.TryGetSingleValue<int>(DicomTag.NumberOfFrames, out int frameCount) ? frameCount : 1;
        if (count < 1 || rows < 1 || columns < 1) throw new ArgumentException("Invalid frame count or dimensions.", nameof(dataset));
        var perFrames = Sequence(dataset, DicomTag.PerFrameFunctionalGroupsSequence);
        var shared = Sequence(dataset, DicomTag.SharedFunctionalGroupsSequence);
        if (perFrames is not null && perFrames.Items.Count != count)
            throw new ArgumentException("Per-frame functional group count differs from NumberOfFrames.", nameof(dataset));
        if (shared is not null && shared.Items.Count != 1)
            throw new ArgumentException("Exactly one shared functional group item is required.", nameof(dataset));
        var sharedItem = shared?.Items[0];
        var frames = new DicomFrameGeometry[count];
        for (int index = 0; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var perFrame = perFrames?.Items[index];
            var position = RequiredValues(Resolve(perFrame, sharedItem, dataset, DicomTag.PlanePositionSequence, DicomTag.ImagePositionPatient), 3, "ImagePositionPatient");
            var orientation = RequiredValues(Resolve(perFrame, sharedItem, dataset, DicomTag.PlaneOrientationSequence, DicomTag.ImageOrientationPatient), 6, "ImageOrientationPatient");
            var spacing = RequiredValues(Resolve(perFrame, sharedItem, dataset, DicomTag.PixelMeasuresSequence, DicomTag.PixelSpacing), 2, "PixelSpacing");
            frames[index] = new(series, reference, rows, columns,
                new(position[0], position[1], position[2]),
                new(orientation[0], orientation[1], orientation[2]),
                new(orientation[3], orientation[4], orientation[5]), spacing[0], spacing[1]);
        }
        return frames;
    }

    private static string RequiredString(DicomDataset dataset, DicomTag tag)
    {
        if (!dataset.TryGetSingleValue<string>(tag, out var value) || string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"Missing required DICOM attribute {tag}.", nameof(dataset));
        return value.Trim();
    }

    private static DicomSequence? Sequence(DicomDataset dataset, DicomTag tag) => dataset.TryGetSequence(tag, out var sequence) ? sequence : null;

    private static double[]? Resolve(DicomDataset? perFrame, DicomDataset? shared, DicomDataset root, DicomTag groupTag, DicomTag valueTag)
    {
        // The precedence matches the existing production geometry resolver without introducing a production dependency.
        return ValuesInGroup(perFrame, groupTag, valueTag) ?? ValuesInGroup(shared, groupTag, valueTag) ?? Values(root, valueTag);
    }

    private static double[]? ValuesInGroup(DicomDataset? parent, DicomTag groupTag, DicomTag valueTag)
    {
        if (parent is null) return null;
        var sequence = Sequence(parent, groupTag);
        if (sequence is null || sequence.Items.Count != 1) return null;
        return Values(sequence.Items[0], valueTag);
    }

    private static double[]? Values(DicomDataset dataset, DicomTag tag) => dataset.TryGetValues<double>(tag, out var values) ? values : null;

    private static double[] RequiredValues(double[]? values, int count, string name)
    {
        if (values is null || values.Length != count || values.Any(value => !double.IsFinite(value)))
            throw new ArgumentException($"Missing or invalid {name} geometry.");
        return values;
    }
}
