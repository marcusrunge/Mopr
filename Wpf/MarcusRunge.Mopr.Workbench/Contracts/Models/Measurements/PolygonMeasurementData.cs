using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements
{
    public class PolygonMeasurementData : MeasurementData
    {
        private const double GeometryTolerance = 1e-9;

        public IList<Point2D> Points { get; set; } = [];

        /// <summary>
        /// Creates a validated defensive copy of the canonical polygon point list.
        /// </summary>
        public PolygonMeasurementData CreateValidatedCopy()
        {
            if (Points is null) throw new ArgumentException("Polygon points must not be null.");
            if (Points.Count < 3) throw new ArgumentException("A polygon must contain at least three points.");
            if (Points.Any(point => point is null || !double.IsFinite(point.X) || !double.IsFinite(point.Y))) throw new ArgumentException("Polygon point coordinates must be finite.");

            List<Point2D> points = Points.Select(point => new Point2D { X = point.X, Y = point.Y }).ToList();
            if (CountDistinctPoints(points) != points.Count) throw new ArgumentException("Polygon vertices must be distinct.");
            if (Math.Abs(CalculateSignedDoubleArea(points)) <= GeometryTolerance) throw new ArgumentException("A polygon must have a non-zero area.");
            if (HasSelfIntersection(points)) throw new ArgumentException("A polygon must not self-intersect.");

            return new PolygonMeasurementData { Points = points };
        }

        private static int CountDistinctPoints(IReadOnlyList<Point2D> points)
        {
            var distinct = new List<Point2D>();
            foreach (Point2D point in points)
            {
                if (!distinct.Any(candidate => AreEqual(candidate, point))) distinct.Add(point);
            }

            return distinct.Count;
        }

        private static double CalculateSignedDoubleArea(IReadOnlyList<Point2D> points)
        {
            double sum = 0;
            for (int index = 0; index < points.Count; index++)
            {
                Point2D current = points[index], next = points[(index + 1) % points.Count];
                sum += current.X * next.Y - next.X * current.Y;
            }

            return sum;
        }

        private static bool HasSelfIntersection(IReadOnlyList<Point2D> points)
        {
            for (int first = 0; first < points.Count; first++)
            {
                int firstNext = (first + 1) % points.Count;
                for (int second = first + 1; second < points.Count; second++)
                {
                    int secondNext = (second + 1) % points.Count;
                    if (first == second || firstNext == second || secondNext == first) continue;
                    if (SegmentsIntersect(points[first], points[firstNext], points[second], points[secondNext])) return true;
                }
            }

            return false;
        }

        private static bool SegmentsIntersect(Point2D firstStart, Point2D firstEnd, Point2D secondStart, Point2D secondEnd)
        {
            double firstSecondStart = Cross(firstStart, firstEnd, secondStart), firstSecondEnd = Cross(firstStart, firstEnd, secondEnd);
            double secondFirstStart = Cross(secondStart, secondEnd, firstStart), secondFirstEnd = Cross(secondStart, secondEnd, firstEnd);
            if (HaveOppositeSigns(firstSecondStart, firstSecondEnd) && HaveOppositeSigns(secondFirstStart, secondFirstEnd)) return true;
            return Math.Abs(firstSecondStart) <= GeometryTolerance && IsOnSegment(firstStart, firstEnd, secondStart)
                || Math.Abs(firstSecondEnd) <= GeometryTolerance && IsOnSegment(firstStart, firstEnd, secondEnd)
                || Math.Abs(secondFirstStart) <= GeometryTolerance && IsOnSegment(secondStart, secondEnd, firstStart)
                || Math.Abs(secondFirstEnd) <= GeometryTolerance && IsOnSegment(secondStart, secondEnd, firstEnd);
        }

        private static double Cross(Point2D start, Point2D end, Point2D point) => (end.X - start.X) * (point.Y - start.Y) - (end.Y - start.Y) * (point.X - start.X);
        private static bool HaveOppositeSigns(double first, double second) => first > GeometryTolerance && second < -GeometryTolerance || first < -GeometryTolerance && second > GeometryTolerance;
        private static bool IsOnSegment(Point2D start, Point2D end, Point2D point) => point.X >= Math.Min(start.X, end.X) - GeometryTolerance && point.X <= Math.Max(start.X, end.X) + GeometryTolerance && point.Y >= Math.Min(start.Y, end.Y) - GeometryTolerance && point.Y <= Math.Max(start.Y, end.Y) + GeometryTolerance;
        private static bool AreEqual(Point2D first, Point2D second) => Math.Abs(first.X - second.X) <= GeometryTolerance && Math.Abs(first.Y - second.Y) <= GeometryTolerance;
    }
}
