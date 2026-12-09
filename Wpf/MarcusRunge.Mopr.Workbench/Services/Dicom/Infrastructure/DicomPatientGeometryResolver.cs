using FellowOakDicom;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System;

namespace MarcusRunge.Mopr.Workbench.Services.Dicom.Infrastructure
{
    internal static class DicomPatientGeometryResolver
    {
        internal static DicomPatientGeometry? Resolve(DicomDataset dataset, int frameIndex)
        {
            if (dataset is null || frameIndex < 0) return null;

            var perFrame = GetPerFrameDataset(dataset, frameIndex);
            var shared = GetFirstSequenceItem(dataset, DicomTag.SharedFunctionalGroupsSequence);
            var spacing = GetValues(perFrame, DicomTag.PixelMeasuresSequence, DicomTag.PixelSpacing, 2) ?? GetValues(shared, DicomTag.PixelMeasuresSequence, DicomTag.PixelSpacing, 2) ?? GetValues(dataset, null, DicomTag.PixelSpacing, 2);
            var position = GetValues(perFrame, DicomTag.PlanePositionSequence, DicomTag.ImagePositionPatient, 3) ?? GetValues(shared, DicomTag.PlanePositionSequence, DicomTag.ImagePositionPatient, 3) ?? GetValues(dataset, null, DicomTag.ImagePositionPatient, 3);
            var orientation = GetValues(perFrame, DicomTag.PlaneOrientationSequence, DicomTag.ImageOrientationPatient, 6) ?? GetValues(shared, DicomTag.PlaneOrientationSequence, DicomTag.ImageOrientationPatient, 6) ?? GetValues(dataset, null, DicomTag.ImageOrientationPatient, 6);
            if (spacing is null || position is null || orientation is null) return null;

            try
            {
                // DICOM stores row spacing first and column spacing second. The first orientation triplet follows increasing columns; the second follows increasing rows.
                return new DicomPatientGeometry(spacing[1], spacing[0], new PatientCoordinate(position[0], position[1], position[2]), new PatientDirection(orientation[0], orientation[1], orientation[2]), new PatientDirection(orientation[3], orientation[4], orientation[5]), GetString(dataset, DicomTag.AnatomicalOrientationType));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static string? GetString(DicomDataset dataset, DicomTag tag) => dataset.TryGetSingleValue<string>(tag, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

        private static DicomDataset? GetPerFrameDataset(DicomDataset dataset, int frameIndex) => dataset.TryGetSequence(DicomTag.PerFrameFunctionalGroupsSequence, out var sequence) && frameIndex < sequence.Items.Count ? sequence.Items[frameIndex] : null;
        private static DicomDataset? GetFirstSequenceItem(DicomDataset dataset, DicomTag tag) => dataset.TryGetSequence(tag, out var sequence) && sequence.Items.Count > 0 ? sequence.Items[0] : null;

        private static double[]? GetValues(DicomDataset? dataset, DicomTag? sequenceTag, DicomTag valueTag, int minimumCount)
        {
            if (dataset is null) return null;
            var source = sequenceTag is null ? dataset : GetFirstSequenceItem(dataset, sequenceTag);
            if (source is null || !source.TryGetValues<double>(valueTag, out var values) || values.Length < minimumCount) return null;
            for (var index = 0; index < minimumCount; index++) if (double.IsNaN(values[index]) || double.IsInfinity(values[index])) return null;
            return values;
        }
    }
}
