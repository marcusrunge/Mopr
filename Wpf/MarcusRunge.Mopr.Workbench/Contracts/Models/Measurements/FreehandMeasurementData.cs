using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements
{
    public class FreehandMeasurementData : MeasurementData
    {
        private const double GeometryTolerance = 1e-9;

        public IList<Point2D> Points { get; set; } = [];

        /// <summary>Creates a validated defensive copy of the canonical freehand contour.</summary>
        public FreehandMeasurementData CreateValidatedCopy()
        {
            if (Points is null) throw new ArgumentException("Freehand points must not be null.");
            if (Points.Count < 3) throw new ArgumentException("A freehand ROI must contain at least three points.");
            if (Points.Any(point => point is null || !double.IsFinite(point.X) || !double.IsFinite(point.Y))) throw new ArgumentException("Freehand point coordinates must be finite.");

            List<Point2D> points = RemoveConsecutiveDuplicates(Points);
            if (points.Count > 1 && AreEqual(points[0], points[^1])) points.RemoveAt(points.Count - 1);
            if (points.Count < 3) throw new ArgumentException("A freehand ROI must contain at least three distinct consecutive points.");
            if (Math.Abs(CalculateSignedDoubleArea(points)) <= GeometryTolerance) throw new ArgumentException("A freehand ROI must have a non-zero area.");

            return new FreehandMeasurementData { Points = points };
        }

        private static bool AreEqual(Point2D left, Point2D right) => left.X.Equals(right.X) && left.Y.Equals(right.Y);
        private static double CalculateSignedDoubleArea(IReadOnlyList<Point2D> points) => Enumerable.Range(0, points.Count).Sum(index => points[index].X * points[(index + 1) % points.Count].Y - points[(index + 1) % points.Count].X * points[index].Y);
        private static List<Point2D> RemoveConsecutiveDuplicates(IEnumerable<Point2D> points)
        {
            List<Point2D> result = [];
            foreach (Point2D point in points)
            {
                if (result.Count == 0 || !AreEqual(result[^1], point)) result.Add(new Point2D { X = point.X, Y = point.Y });
            }
            return result;
        }
    }
}
