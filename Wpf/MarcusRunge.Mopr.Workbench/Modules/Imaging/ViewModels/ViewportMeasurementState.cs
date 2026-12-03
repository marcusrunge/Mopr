using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using System;
using System.Collections.Generic;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed class ViewportMeasurementState
    {
        private readonly List<Point2D> _freehandPoints = [], _polygonPoints = [];

        public ViewportMeasurementState(MeasurementType measurementType = MeasurementType.Length) => SetMeasurementType(measurementType);

        public MeasurementType MeasurementType { get; private set; }
        public IReadOnlyList<Point2D> FreehandPoints => _freehandPoints;
        public IReadOnlyList<Point2D> PolygonPoints => _polygonPoints;
        public bool CanCompleteFreehand => MeasurementType == MeasurementType.Freehand && _freehandPoints.Count >= 3;
        public bool CanCompletePolygon => MeasurementType == MeasurementType.Polygon && _polygonPoints.Count >= 3;
        public int RequiredPointCount => MeasurementType switch
        {
            MeasurementType.Length or MeasurementType.Ellipse or MeasurementType.Rectangle => 2,
            MeasurementType.Angle or MeasurementType.Polygon or MeasurementType.Freehand => 3,
            _ => throw new InvalidOperationException($"Measurement type '{MeasurementType}' is not supported.")
        };
        public int PointCount => MeasurementType == MeasurementType.Freehand ? _freehandPoints.Count : MeasurementType == MeasurementType.Polygon ? _polygonPoints.Count : HasPoint1 ? HasVertex && MeasurementType == MeasurementType.Angle ? HasPoint2 ? 3 : 2 : HasPoint2 ? 2 : 1 : 0;
        public bool HasPoint1 => Point1X.HasValue && Point1Y.HasValue;
        public bool HasVertex => VertexX.HasValue && VertexY.HasValue;
        public bool HasPoint2 => Point2X.HasValue && Point2Y.HasValue;
        public bool IsComplete => MeasurementType is not (MeasurementType.Polygon or MeasurementType.Freehand or MeasurementType.Annotation) && PointCount == RequiredPointCount;
        public double? Point1X { get; private set; }
        public double? Point1Y { get; private set; }
        public double? VertexX { get; private set; }
        public double? VertexY { get; private set; }
        public double? Point2X { get; private set; }
        public double? Point2Y { get; private set; }
        public double? PreviewPointX { get; private set; }
        public double? PreviewPointY { get; private set; }
        public bool HasPreviewPoint => PreviewPointX.HasValue && PreviewPointY.HasValue;

        public void Clear()
        {
            Point1X = Point1Y = VertexX = VertexY = Point2X = Point2Y = PreviewPointX = PreviewPointY = null;
            _freehandPoints.Clear();
            _polygonPoints.Clear();
        }

        public void SetMeasurementType(MeasurementType measurementType)
        {
            if (measurementType is not (MeasurementType.Length or MeasurementType.Angle or MeasurementType.Ellipse or MeasurementType.Rectangle or MeasurementType.Polygon or MeasurementType.Freehand or MeasurementType.Annotation)) throw new ArgumentOutOfRangeException(nameof(measurementType), measurementType, "The measurement type is not supported.");
            if (MeasurementType == measurementType) return;
            Clear();
            MeasurementType = measurementType;
        }

        public bool TrySetNextPoint(double imageX, double imageY)
        {
            if (!double.IsFinite(imageX) || !double.IsFinite(imageY)) return false;
            if (MeasurementType is MeasurementType.Polygon or MeasurementType.Freehand or MeasurementType.Annotation)
            {
                List<Point2D> points = MeasurementType == MeasurementType.Freehand ? _freehandPoints : _polygonPoints;
                if (points.Count > 0 && points[^1].X == imageX && points[^1].Y == imageY) return false;
                points.Add(new Point2D { X = imageX, Y = imageY });
                if (points.Count == 1) { Point1X = imageX; Point1Y = imageY; }
                return true;
            }
            if (!HasPoint1) { Point1X = imageX; Point1Y = imageY; return true; }
            if (MeasurementType == MeasurementType.Angle && !HasVertex) { VertexX = imageX; VertexY = imageY; return true; }
            if (HasPoint2) return false;
            if (MeasurementType == MeasurementType.Angle && ((imageX == VertexX && imageY == VertexY) || (Point1X == VertexX && Point1Y == VertexY))) return false;
            Point2X = imageX;
            Point2Y = imageY;
            return true;
        }

        public void SetPreviewPoint(double imageX, double imageY)
        {
            if (!double.IsFinite(imageX) || !double.IsFinite(imageY)) { ClearPreviewPoint(); return; }
            PreviewPointX = imageX;
            PreviewPointY = imageY;
        }

        public void ClearPreviewPoint() => PreviewPointX = PreviewPointY = null;
    }
}
