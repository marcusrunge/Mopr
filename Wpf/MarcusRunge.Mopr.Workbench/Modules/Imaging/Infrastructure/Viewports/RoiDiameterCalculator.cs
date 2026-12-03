using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal enum RoiDiameterUnit { Pixels, Millimeters }

    internal readonly record struct RoiDiameterStatistics(double MinimumFeret, double MaximumFeret, double MeanFeret, double EquivalentCircular, RoiDiameterUnit Unit)
    {
        public static RoiDiameterStatistics Empty(RoiDiameterUnit unit) => new(0, 0, 0, 0, unit);
    }

    internal static class RoiDiameterCalculator
    {
        private const int MeanDirectionCount = 180;

        public static RoiDiameterStatistics Calculate(IReadOnlyList<Point2D> contour, double area, double? pixelSpacingX, double? pixelSpacingY)
        {
            ArgumentNullException.ThrowIfNull(contour);
            if (contour.Count < 3 || !double.IsFinite(area) || area <= 0) return RoiDiameterStatistics.Empty(GetUnit(pixelSpacingX, pixelSpacingY));
            if (contour.Any(point => point is null || !double.IsFinite(point.X) || !double.IsFinite(point.Y))) throw new ArgumentException("ROI contour coordinates must be finite.", nameof(contour));

            bool hasSpacing = HasPixelSpacing(pixelSpacingX, pixelSpacingY);
            double spacingX = hasSpacing ? pixelSpacingX!.Value : 1, spacingY = hasSpacing ? pixelSpacingY!.Value : 1;
            List<Point2D> scaled = [.. contour.Select(point => new Point2D { X = point.X * spacingX, Y = point.Y * spacingY })];
            List<Point2D> hull = CreateConvexHull(scaled);
            if (hull.Count < 3) return RoiDiameterStatistics.Empty(hasSpacing ? RoiDiameterUnit.Millimeters : RoiDiameterUnit.Pixels);

            double minimum = CalculateMinimumFeret(hull);
            double maximum = CalculateMaximumFeret(hull);
            double sum = 0;
            for (int direction = 0; direction < MeanDirectionCount; direction++)
            {
                double radians = direction * Math.PI / MeanDirectionCount;
                sum += CalculateProjectionWidth(hull, Math.Cos(radians), Math.Sin(radians));
            }

            double scaledArea = area * spacingX * spacingY;
            return new RoiDiameterStatistics(minimum, maximum, sum / MeanDirectionCount, 2 * Math.Sqrt(scaledArea / Math.PI), hasSpacing ? RoiDiameterUnit.Millimeters : RoiDiameterUnit.Pixels);
        }

        private static double CalculateMaximumFeret(IReadOnlyList<Point2D> hull)
        {
            double maximumSquared = 0;
            for (int first = 0; first < hull.Count; first++)
            {
                for (int second = first + 1; second < hull.Count; second++)
                {
                    double deltaX = hull[second].X - hull[first].X, deltaY = hull[second].Y - hull[first].Y;
                    maximumSquared = Math.Max(maximumSquared, deltaX * deltaX + deltaY * deltaY);
                }
            }
            return Math.Sqrt(maximumSquared);
        }

        private static double CalculateMinimumFeret(IReadOnlyList<Point2D> hull)
        {
            double minimum = double.PositiveInfinity;
            for (int index = 0; index < hull.Count; index++)
            {
                Point2D start = hull[index], end = hull[(index + 1) % hull.Count];
                double edgeX = end.X - start.X, edgeY = end.Y - start.Y, length = Math.Sqrt(edgeX * edgeX + edgeY * edgeY);
                if (length <= 0) continue;
                minimum = Math.Min(minimum, CalculateProjectionWidth(hull, -edgeY / length, edgeX / length));
            }
            return double.IsFinite(minimum) ? minimum : 0;
        }

        private static double CalculateProjectionWidth(IReadOnlyList<Point2D> points, double axisX, double axisY)
        {
            double minimum = double.PositiveInfinity, maximum = double.NegativeInfinity;
            foreach (Point2D point in points)
            {
                double projection = point.X * axisX + point.Y * axisY;
                minimum = Math.Min(minimum, projection);
                maximum = Math.Max(maximum, projection);
            }
            return maximum - minimum;
        }

        private static List<Point2D> CreateConvexHull(IReadOnlyList<Point2D> points)
        {
            List<Point2D> sorted = [.. points.GroupBy(point => (point.X, point.Y)).Select(group => group.First()).OrderBy(point => point.X).ThenBy(point => point.Y)];
            if (sorted.Count <= 1) return sorted;
            List<Point2D> lower = [], upper = [];
            foreach (Point2D point in sorted)
            {
                while (lower.Count >= 2 && Cross(lower[^2], lower[^1], point) <= 0) lower.RemoveAt(lower.Count - 1);
                lower.Add(point);
            }
            for (int index = sorted.Count - 1; index >= 0; index--)
            {
                Point2D point = sorted[index];
                while (upper.Count >= 2 && Cross(upper[^2], upper[^1], point) <= 0) upper.RemoveAt(upper.Count - 1);
                upper.Add(point);
            }
            lower.RemoveAt(lower.Count - 1);
            upper.RemoveAt(upper.Count - 1);
            return [.. lower, .. upper];
        }

        private static double Cross(Point2D origin, Point2D left, Point2D right) => (left.X - origin.X) * (right.Y - origin.Y) - (left.Y - origin.Y) * (right.X - origin.X);
        private static RoiDiameterUnit GetUnit(double? x, double? y) => HasPixelSpacing(x, y) ? RoiDiameterUnit.Millimeters : RoiDiameterUnit.Pixels;
        private static bool HasPixelSpacing(double? x, double? y) => x.HasValue && y.HasValue && double.IsFinite(x.Value) && double.IsFinite(y.Value) && x.Value > 0 && y.Value > 0;
    }
}
