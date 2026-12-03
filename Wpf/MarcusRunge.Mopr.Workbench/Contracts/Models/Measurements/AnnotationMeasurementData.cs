using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements
{
    public class AnnotationMeasurementData : MeasurementData
    {
        public const int MaximumTextLength = 500;

        public Point2D Location { get; set; } = new Point2D();
        public string? Text { get; set; }

        /// <summary>
        /// Creates a validated copy while preserving intentional line breaks in the annotation content.
        /// </summary>
        public AnnotationMeasurementData CreateValidatedCopy()
        {
            if (Location is null || !double.IsFinite(Location.X) || !double.IsFinite(Location.Y)) throw new InvalidOperationException("The annotation location must contain finite image coordinates.");
            string normalizedText = NormalizeText(Text);
            if (string.IsNullOrWhiteSpace(normalizedText)) throw new InvalidOperationException("The annotation text must not be empty.");
            if (normalizedText.Length > MaximumTextLength) throw new InvalidOperationException($"The annotation text must not exceed {MaximumTextLength} characters.");
            return new AnnotationMeasurementData { Version = Version, Location = new Point2D { X = Location.X, Y = Location.Y }, Text = normalizedText };
        }

        private static string NormalizeText(string? text) => (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
    }
}
