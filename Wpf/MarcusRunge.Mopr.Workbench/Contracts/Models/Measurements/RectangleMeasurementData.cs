using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements
{
    public class RectangleMeasurementData : MeasurementData
    {
        public Point2D Center { get; set; } = new Point2D();
        public double Height { get; set; }
        public double RotationDegrees { get; set; }
        public double Width { get; set; }

        /// <summary>
        /// Creates a validated copy with rotation normalized to the canonical half-turn range.
        /// </summary>
        public RectangleMeasurementData CreateValidatedCopy()
        {
            if (Center is null || !double.IsFinite(Center.X) || !double.IsFinite(Center.Y)) throw new ArgumentException("Rectangle center coordinates must be finite.");
            if (!double.IsFinite(Width) || Width <= 0) throw new ArgumentException("Rectangle width must be finite and greater than zero.");
            if (!double.IsFinite(Height) || Height <= 0) throw new ArgumentException("Rectangle height must be finite and greater than zero.");

            return new RectangleMeasurementData
            {
                Version = Version,
                Center = new Point2D { X = Center.X, Y = Center.Y },
                Width = Width,
                Height = Height,
                RotationDegrees = NormalizeRotationDegrees(RotationDegrees)
            };
        }

        /// <summary>
        /// Normalizes a finite rotation to the range from zero inclusive to 180 degrees exclusive.
        /// </summary>
        public static double NormalizeRotationDegrees(double rotationDegrees)
        {
            if (!double.IsFinite(rotationDegrees)) throw new ArgumentOutOfRangeException(nameof(rotationDegrees), rotationDegrees, "Rectangle rotation must be finite.");

            double normalizedRotation = rotationDegrees % 180;
            if (normalizedRotation < 0) normalizedRotation += 180;
            return normalizedRotation == 0 ? 0 : normalizedRotation;
        }
    }
}
