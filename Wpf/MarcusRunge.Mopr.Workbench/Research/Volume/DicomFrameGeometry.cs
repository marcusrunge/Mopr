namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Geometry metadata of one DICOM image frame, without decoded pixel values.</summary>
public sealed record DicomFrameGeometry(
    string SeriesInstanceUid,
    string FrameOfReferenceUid,
    int Rows,
    int Columns,
    Vector3D ImagePositionPatient,
    Vector3D RowDirection,
    Vector3D ColumnDirection,
    double RowSpacing,
    double ColumnSpacing);

/// <summary>Validated spatial ordering and regular-grid geometry for a DICOM frame stack.</summary>
public sealed record ValidatedDicomStack(VolumeGeometry Geometry, int Width, int Height, int[] SortedFrameIndices)
{
    public int Depth => SortedFrameIndices.Length;
}

/// <summary>Validates a regular DICOM LPS frame stack independently of pixel decoding.</summary>
public static class DicomStackGeometryValidator
{
    private const double DirectionTolerance = 1e-6;
    private const double SpacingTolerance = 1e-5;
    private const double PositionToleranceMm = 1e-4;

    public static ValidatedDicomStack Validate(IReadOnlyList<DicomFrameGeometry> frames, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count < 2) throw new ArgumentException("At least two frames are required to establish slice spacing.", nameof(frames));
        cancellationToken.ThrowIfCancellationRequested();
        var first = frames[0] ?? throw new ArgumentException("Null frame metadata is not supported.", nameof(frames));
        ValidateFrame(first);
        var normal = first.RowDirection.Cross(first.ColumnDirection).Unit();
        var orientation = new VolumeOrientation(first.RowDirection, first.ColumnDirection, normal);
        var positions = new Vector3D[frames.Count];
        for (int index = 0; index < frames.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var frame = frames[index] ?? throw new ArgumentException("Null frame metadata is not supported.", nameof(frames));
            ValidateFrame(frame);
            if (frame.SeriesInstanceUid != first.SeriesInstanceUid || frame.FrameOfReferenceUid != first.FrameOfReferenceUid)
                throw new ArgumentException("Series or frame-of-reference UID differs across frames.", nameof(frames));
            if (frame.Rows != first.Rows || frame.Columns != first.Columns)
                throw new ArgumentException("Image dimensions differ across frames.", nameof(frames));
            if ((frame.RowDirection - first.RowDirection).Length > DirectionTolerance || (frame.ColumnDirection - first.ColumnDirection).Length > DirectionTolerance)
                throw new ArgumentException("Image orientations differ across frames.", nameof(frames));
            if (!Near(frame.RowSpacing, first.RowSpacing) || !Near(frame.ColumnSpacing, first.ColumnSpacing))
                throw new ArgumentException("Pixel spacing differs across frames.", nameof(frames));
            positions[index] = frame.ImagePositionPatient;
        }

        var analysis = SlicePositions.Analyze(positions, normal);
        if (analysis.HasDuplicates) throw new ArgumentException("Duplicate slice positions are not supported.", nameof(frames));
        if (!analysis.IsUniform || analysis.NominalSpacing is not > 0)
            throw new ArgumentException("Nonuniform slice spacing is not supported.", nameof(frames));

        var sorted = analysis.SortedOriginalIndices;
        var origin = positions[sorted[0]];
        double spacingZ = analysis.NominalSpacing.Value;
        for (int k = 0; k < sorted.Length; k++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // An orthogonal scalar grid cannot represent per-slice in-plane displacement or gantry tilt.
            var expected = origin + (k * spacingZ) * normal;
            if ((positions[sorted[k]] - expected).Length > PositionToleranceMm + k * spacingZ * 1e-6)
                throw new ArgumentException("Slice origins do not form a regular orthogonal grid.", nameof(frames));
        }

        // DICOM Pixel Spacing is row spacing followed by column spacing; voxel X follows columns.
        var geometry = new VolumeGeometry(origin, new(first.ColumnSpacing, first.RowSpacing, spacingZ), orientation);
        return new(geometry, first.Columns, first.Rows, sorted.ToArray());
    }

    private static bool Near(double a, double b) => Math.Abs(a - b) <= SpacingTolerance * Math.Max(1, Math.Max(Math.Abs(a), Math.Abs(b)));

    private static void ValidateFrame(DicomFrameGeometry frame)
    {
        if (string.IsNullOrWhiteSpace(frame.SeriesInstanceUid) || string.IsNullOrWhiteSpace(frame.FrameOfReferenceUid))
            throw new ArgumentException("Series and frame-of-reference UIDs are required.");
        if (frame.Rows <= 0 || frame.Columns <= 0 || !frame.ImagePositionPatient.IsFinite)
            throw new ArgumentException("Image dimensions and position must be valid.");
        if (!double.IsFinite(frame.RowSpacing) || !double.IsFinite(frame.ColumnSpacing) || frame.RowSpacing <= 0 || frame.ColumnSpacing <= 0)
            throw new ArgumentException("Pixel spacing must be finite and positive.");
        if (!frame.RowDirection.IsFinite || !frame.ColumnDirection.IsFinite ||
            Math.Abs(frame.RowDirection.Length - 1) > DirectionTolerance || Math.Abs(frame.ColumnDirection.Length - 1) > DirectionTolerance ||
            Math.Abs(frame.RowDirection.Dot(frame.ColumnDirection)) > DirectionTolerance)
            throw new ArgumentException("Image orientation must contain orthogonal unit directions.");
    }
}
