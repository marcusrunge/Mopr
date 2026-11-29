using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using System;
using System.Windows;
using System.Windows.Media;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal readonly record struct AngleOverlayArc(PathGeometry Geometry, Point LabelPosition, double SweepDegrees);

    internal static class AngleOverlayGeometry
    {
        public static bool TryCreate(Point point1, Point vertex, Point point2, AngleMeasurementMode mode, out AngleOverlayArc arc)
        {
            arc = default;
            if (mode is not (AngleMeasurementMode.Inner or AngleMeasurementMode.Reflex)) return false;

            var vector1 = point1 - vertex;
            var vector2 = point2 - vertex;
            var length1 = vector1.Length;
            var length2 = vector2.Length;
            if (!double.IsFinite(length1) || !double.IsFinite(length2) || length1 == 0.0 || length2 == 0.0) return false;

            var startDegrees = Math.Atan2(vector1.Y, vector1.X) * (180.0 / Math.PI);
            var endDegrees = Math.Atan2(vector2.Y, vector2.X) * (180.0 / Math.PI);
            var clockwiseSweep = (endDegrees - startDegrees + 360.0) % 360.0;
            var innerSweep = clockwiseSweep <= 180.0 ? clockwiseSweep : clockwiseSweep - 360.0;
            var sweep = mode == AngleMeasurementMode.Inner ? innerSweep : innerSweep >= 0.0 ? innerSweep - 360.0 : innerSweep + 360.0;
            var radius = Math.Max(24.0, Math.Min(50.0, Math.Min(length1, length2) * 0.45));
            var start = PointOnCircle(vertex, radius, startDegrees);
            var figure = new PathFigure { StartPoint = start, IsClosed = Math.Abs(sweep) >= 360.0 - 1e-10 };
            var sweepDirection = sweep >= 0.0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;

            if (figure.IsClosed)
            {
                Point opposite = PointOnCircle(vertex, radius, startDegrees + Math.Sign(sweep) * 180.0);
                figure.Segments.Add(CreateArcSegment(opposite, radius, false, sweepDirection));
                figure.Segments.Add(CreateArcSegment(start, radius, false, sweepDirection));
            }
            else if (Math.Abs(sweep) > 1e-10)
            {
                Point end = PointOnCircle(vertex, radius, startDegrees + sweep);
                figure.Segments.Add(CreateArcSegment(end, radius, Math.Abs(sweep) > 180.0, sweepDirection));
            }

            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            arc = new AngleOverlayArc(geometry, PointOnCircle(vertex, radius + 16.0, startDegrees + sweep / 2.0), sweep);
            return true;
        }

        private static ArcSegment CreateArcSegment(Point point, double radius, bool isLargeArc, SweepDirection sweepDirection) => new(point, new Size(radius, radius), 0.0, isLargeArc, sweepDirection, true);

        private static Point PointOnCircle(Point center, double radius, double angleDegrees)
        {
            var angle = angleDegrees * (Math.PI / 180.0);
            return new Point(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle));
        }
    }
}
