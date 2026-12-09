using System;

namespace MarcusRunge.Mopr.Workbench.Services.Dicom.Models
{
    /// <summary>
    /// Contains the complete DICOM geometry required to map image pixels into patient space.
    /// </summary>
    public sealed class DicomPatientGeometry
    {
        public DicomPatientGeometry(double pixelSpacingX, double pixelSpacingY, PatientCoordinate imagePosition, PatientDirection columnDirection, PatientDirection rowDirection, string? anatomicalOrientationType = null)
        {
            if (!IsFinitePositive(pixelSpacingX)) throw new ArgumentOutOfRangeException(nameof(pixelSpacingX));
            if (!IsFinitePositive(pixelSpacingY)) throw new ArgumentOutOfRangeException(nameof(pixelSpacingY));
            if (!IsFinite(imagePosition.X) || !IsFinite(imagePosition.Y) || !IsFinite(imagePosition.Z)) throw new ArgumentException("The image position must contain finite values.", nameof(imagePosition));
            if (!IsValidDirection(columnDirection)) throw new ArgumentException("The column direction must be a finite non-zero vector.", nameof(columnDirection));
            if (!IsValidDirection(rowDirection)) throw new ArgumentException("The row direction must be a finite non-zero vector.", nameof(rowDirection));
            if (Math.Abs(columnDirection.Dot(rowDirection)) / Math.Sqrt(columnDirection.LengthSquared * rowDirection.LengthSquared) > 1e-4) throw new ArgumentException("The DICOM row and column directions must be orthogonal.", nameof(rowDirection));

            PixelSpacingX = pixelSpacingX;
            PixelSpacingY = pixelSpacingY;
            ImagePosition = imagePosition;
            ColumnDirection = columnDirection;
            RowDirection = rowDirection;
            AnatomicalOrientationType = string.IsNullOrWhiteSpace(anatomicalOrientationType) ? null : anatomicalOrientationType.Trim();
        }

        public string? AnatomicalOrientationType { get; }
        public bool UsesBipedPatientAxes => AnatomicalOrientationType is null || string.Equals(AnatomicalOrientationType, "BIPED", StringComparison.OrdinalIgnoreCase);
        public PatientDirection ColumnDirection { get; }
        public PatientCoordinate ImagePosition { get; }
        public double PixelSpacingX { get; }
        public double PixelSpacingY { get; }
        public PatientDirection RowDirection { get; }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        private static bool IsFinitePositive(double value) => IsFinite(value) && value > 0;
        private static bool IsValidDirection(PatientDirection value) => IsFinite(value.X) && IsFinite(value.Y) && IsFinite(value.Z) && value.LengthSquared > 1e-12;
    }
}
