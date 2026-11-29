using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using System;

namespace MarcusRunge.Mopr.Workbench.Contracts.Imaging
{
    /// <summary>
    /// Represents the persistable business state of one imaging measurement.
    /// </summary>
    public sealed record ImagingMeasurementChangeData
    {
        /// <summary>
        /// Initializes one validated imaging measurement state.
        /// </summary>
        public ImagingMeasurementChangeData(MeasurementType measurementType, MeasurementData data, string? title = null, string? description = null)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (!MatchesType(measurementType, data)) throw new ArgumentException($"Measurement type '{measurementType}' does not match data type '{data.GetType().Name}'.", nameof(data));
            data = data is RectangleMeasurementData rectangle ? rectangle.CreateValidatedCopy() : data;
            ValidateCoordinates(data);

            MeasurementType = measurementType;
            Data = data;
            Title = title;
            Description = description;
        }

        public MeasurementType MeasurementType { get; }
        public MeasurementData Data { get; }
        public string? Title { get; }
        public string? Description { get; }

        private static bool MatchesType(MeasurementType measurementType, MeasurementData data) => (measurementType, data) switch
        {
            (MeasurementType.Angle, AngleMeasurementData) => true,
            (MeasurementType.Annotation, AnnotationMeasurementData) => true,
            (MeasurementType.Area, AreaMeasurementData) => true,
            (MeasurementType.Ellipse, EllipseMeasurementData) => true,
            (MeasurementType.Freehand, FreehandMeasurementData) => true,
            (MeasurementType.Length, LengthMeasurementData) => true,
            (MeasurementType.Point, PointMeasurementData) => true,
            (MeasurementType.Polygon, PolygonMeasurementData) => true,
            (MeasurementType.Rectangle, RectangleMeasurementData) => true,
            (MeasurementType.Roi3D, Roi3DMeasurementData) => true,
            (MeasurementType.Segmentation, SegmentationMeasurementData) => true,
            (MeasurementType.Volume, VolumeMeasurementData) => true,
            _ => false
        };

        private static void ValidateCoordinates(MeasurementData data)
        {
            if (data is LengthMeasurementData length && (!IsFinite(length.StartPoint) || !IsFinite(length.EndPoint))) throw new ArgumentException("Measurement coordinates must be finite.", nameof(data));
            if (data is not AngleMeasurementData angle) return;
            if (!IsFinite(angle.Point1) || !IsFinite(angle.Vertex) || !IsFinite(angle.Point2)) throw new ArgumentException("Measurement coordinates must be finite.", nameof(data));
            if ((angle.Point1.X == angle.Vertex.X && angle.Point1.Y == angle.Vertex.Y) || (angle.Point2.X == angle.Vertex.X && angle.Point2.Y == angle.Vertex.Y)) throw new ArgumentException("An angle requires two non-zero arms from its vertex.", nameof(data));
        }

        private static bool IsFinite(Point2D? point) => point is not null && double.IsFinite(point.X) && double.IsFinite(point.Y);
    }
}