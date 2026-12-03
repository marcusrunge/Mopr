using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal readonly record struct FreehandBounds(double Left, double Top, double Right, double Bottom)
    {
        public double Width => Right - Left;
        public double Height => Bottom - Top;
    }

    internal sealed class FreehandOverlayGeometry
    {
        private const double GeometryTolerance = 1e-9;
        private readonly IReadOnlyList<Point> _points;

        private FreehandOverlayGeometry(IReadOnlyList<Point> points) => _points = points;

        public double Area => Math.Abs(SignedDoubleArea) / 2.0;
        public FreehandBounds Bounds => new(_points.Min(point => point.X), _points.Min(point => point.Y), _points.Max(point => point.X), _points.Max(point => point.Y));
        public double Perimeter => Enumerable.Range(0, _points.Count).Sum(index => Distance(_points[index], _points[(index + 1) % _points.Count]));
        public IReadOnlyList<Point> Points => _points;

        private double SignedDoubleArea => Enumerable.Range(0, _points.Count).Sum(index => _points[index].X * _points[(index + 1) % _points.Count].Y - _points[(index + 1) % _points.Count].X * _points[index].Y);

        public static FreehandOverlayGeometry FromData(FreehandMeasurementData data)
        {
            ArgumentNullException.ThrowIfNull(data);
            FreehandMeasurementData copy = data.CreateValidatedCopy();
            return new FreehandOverlayGeometry([.. copy.Points.Select(point => new Point(point.X, point.Y))]);
        }

        public bool ContainsImagePoint(Point point)
        {
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y)) return false;
            if (DistanceToContour(point) <= GeometryTolerance) return true;

            bool inside = false;
            for (int current = 0, previous = _points.Count - 1; current < _points.Count; previous = current++)
            {
                Point a = _points[current], b = _points[previous];
                bool crosses = a.Y > point.Y != b.Y > point.Y && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X;
                if (crosses) inside = !inside;
            }

            return inside;
        }

        public double DistanceToContour(Point point) => Enumerable.Range(0, _points.Count).Min(index => DistanceToSegment(point, _points[index], _points[(index + 1) % _points.Count]));

        public int FindVertex(Point point, double tolerance)
        {
            if (!double.IsFinite(tolerance) || tolerance < 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
            int nearest = -1;
            double nearestDistance = tolerance;
            for (int index = 0; index < _points.Count; index++)
            {
                double distance = Distance(point, _points[index]);
                if (distance <= nearestDistance) { nearest = index; nearestDistance = distance; }
            }

            return nearest;
        }

        public bool IsNearContour(Point point, double tolerance)
        {
            if (!double.IsFinite(tolerance) || tolerance < 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
            return DistanceToContour(point) <= tolerance;
        }

        public FreehandOverlayGeometry Move(double deltaX, double deltaY)
        {
            if (!double.IsFinite(deltaX) || !double.IsFinite(deltaY)) throw new ArgumentException("Freehand movement must be finite.");
            return new FreehandOverlayGeometry([.. _points.Select(point => new Point(point.X + deltaX, point.Y + deltaY))]);
        }

        public FreehandOverlayGeometry MoveVertex(int index, Point imagePoint)
        {
            if (index < 0 || index >= _points.Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (!double.IsFinite(imagePoint.X) || !double.IsFinite(imagePoint.Y)) throw new ArgumentException("Freehand vertex coordinates must be finite.", nameof(imagePoint));
            Point[] updated = [.. _points];
            updated[index] = imagePoint;
            return FromData(new FreehandMeasurementData { Points = [.. updated.Select(point => new Point2D { X = point.X, Y = point.Y })] });
        }

        public FreehandMeasurementData ToData() => new() { Points = [.. _points.Select(point => new Point2D { X = point.X, Y = point.Y })] };

        private static double Distance(Point first, Point second) => Math.Sqrt(Square(second.X - first.X) + Square(second.Y - first.Y));

        private static double DistanceToSegment(Point point, Point start, Point end)
        {
            double deltaX = end.X - start.X, deltaY = end.Y - start.Y, squaredLength = Square(deltaX) + Square(deltaY);
            if (squaredLength <= GeometryTolerance) return Distance(point, start);
            double projection = Math.Clamp(((point.X - start.X) * deltaX + (point.Y - start.Y) * deltaY) / squaredLength, 0, 1);
            return Distance(point, new Point(start.X + projection * deltaX, start.Y + projection * deltaY));
        }

        private static double Square(double value) => value * value;
    }
}