using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal static class FreehandPointReducer
    {
        public const double DefaultMinimumDistance = 1.5;
        public const double DefaultSimplificationTolerance = 0.75;

        public static IReadOnlyList<Point2D> Reduce(IReadOnlyList<Point2D> source, double minimumDistance = DefaultMinimumDistance, double tolerance = DefaultSimplificationTolerance)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (!double.IsFinite(minimumDistance) || minimumDistance < 0) throw new ArgumentOutOfRangeException(nameof(minimumDistance));
            if (!double.IsFinite(tolerance) || tolerance < 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
            if (source.Count == 0) return [];
            if (source.Any(point => point is null || !double.IsFinite(point.X) || !double.IsFinite(point.Y))) throw new ArgumentException("Freehand points must be finite.", nameof(source));

            List<Point2D> sampled = SampleByDistance(source, minimumDistance);
            if (sampled.Count < 3) return Clone(sampled);

            // Simplify a temporarily closed contour while keeping the canonical persisted list open.
            List<Point2D> closed = Clone(sampled);
            closed.Add(Clone(sampled[0]));
            List<Point2D> simplified = DouglasPeucker(closed, tolerance);
            if (simplified.Count > 1 && AreEqual(simplified[0], simplified[^1])) simplified.RemoveAt(simplified.Count - 1);
            return simplified.Count >= 3 ? simplified : Clone(sampled);
        }

        private static List<Point2D> SampleByDistance(IReadOnlyList<Point2D> source, double minimumDistance)
        {
            List<Point2D> result = [Clone(source[0])];
            double squaredMinimumDistance = minimumDistance * minimumDistance;
            for (int index = 1; index < source.Count; index++)
            {
                Point2D candidate = source[index];
                Point2D previous = result[^1];
                double deltaX = candidate.X - previous.X, deltaY = candidate.Y - previous.Y;
                if (deltaX * deltaX + deltaY * deltaY >= squaredMinimumDistance) result.Add(Clone(candidate));
            }
            if (source.Count > 1 && !AreEqual(result[^1], source[^1])) result.Add(Clone(source[^1]));
            return result;
        }

        private static List<Point2D> DouglasPeucker(IReadOnlyList<Point2D> points, double tolerance)
        {
            if (points.Count <= 2 || tolerance == 0) return Clone(points);
            bool[] keep = new bool[points.Count];
            keep[0] = keep[^1] = true;
            Stack<(int Start, int End)> ranges = new();
            ranges.Push((0, points.Count - 1));
            double squaredTolerance = tolerance * tolerance;
            while (ranges.Count > 0)
            {
                (int start, int end) = ranges.Pop();
                int farthestIndex = -1;
                double farthestDistance = squaredTolerance;
                for (int index = start + 1; index < end; index++)
                {
                    double distance = SquaredSegmentDistance(points[index], points[start], points[end]);
                    if (distance <= farthestDistance) continue;
                    farthestDistance = distance;
                    farthestIndex = index;
                }
                if (farthestIndex < 0) continue;
                keep[farthestIndex] = true;
                ranges.Push((start, farthestIndex));
                ranges.Push((farthestIndex, end));
            }
            return [.. points.Where((_, index) => keep[index]).Select(Clone)];
        }

        private static double SquaredSegmentDistance(Point2D point, Point2D start, Point2D end)
        {
            double deltaX = end.X - start.X, deltaY = end.Y - start.Y;
            if (deltaX == 0 && deltaY == 0) return SquaredDistance(point, start);
            double projection = Math.Clamp(((point.X - start.X) * deltaX + (point.Y - start.Y) * deltaY) / (deltaX * deltaX + deltaY * deltaY), 0, 1);
            double projectedX = start.X + projection * deltaX, projectedY = start.Y + projection * deltaY;
            double offsetX = point.X - projectedX, offsetY = point.Y - projectedY;
            return offsetX * offsetX + offsetY * offsetY;
        }

        private static bool AreEqual(Point2D left, Point2D right) => left.X.Equals(right.X) && left.Y.Equals(right.Y);
        private static Point2D Clone(Point2D point) => new() { X = point.X, Y = point.Y };
        private static List<Point2D> Clone(IEnumerable<Point2D> points) => [.. points.Select(Clone)];
        private static double SquaredDistance(Point2D left, Point2D right) { double deltaX = left.X - right.X, deltaY = left.Y - right.Y; return deltaX * deltaX + deltaY * deltaY; }
    }
}
