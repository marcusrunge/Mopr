using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using System;
using System.Collections.Generic;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal sealed class RectangleOverlayGeometry
    {
        private readonly Point[] _cornersImage;

        private RectangleOverlayGeometry(Point centerImage, double width, double height, double rotationDegrees)
        {
            CenterImage = centerImage;
            Width = width;
            Height = height;
            RotationDegrees = rotationDegrees;
            double halfWidth = width / 2.0;
            double halfHeight = height / 2.0;
            _cornersImage =
            [
                LocalToImage(new Point(-halfWidth, -halfHeight)),
                LocalToImage(new Point(halfWidth, -halfHeight)),
                LocalToImage(new Point(halfWidth, halfHeight)),
                LocalToImage(new Point(-halfWidth, halfHeight))
            ];
            foreach (Point corner in _cornersImage)
            {
                if (!double.IsFinite(corner.X) || !double.IsFinite(corner.Y)) throw new ArgumentException("Rectangle corners must have finite image coordinates.");
            }
        }

        public Point CenterImage { get; }
        public IReadOnlyList<Point> CornersImage => _cornersImage;
        public double Height { get; }
        public double RotationDegrees { get; }
        public double Width { get; }

        public static RectangleOverlayGeometry Create(RectangleMeasurementData data)
        {
            ArgumentNullException.ThrowIfNull(data);
            RectangleMeasurementData validData = data.CreateValidatedCopy();
            return new RectangleOverlayGeometry(new Point(validData.Center.X, validData.Center.Y), validData.Width, validData.Height, validData.RotationDegrees);
        }

        public Point ImageToLocal(Point imagePoint)
        {
            double angle = RotationDegrees * (Math.PI / 180.0);
            double dx = imagePoint.X - CenterImage.X;
            double dy = imagePoint.Y - CenterImage.Y;
            return new Point(dx * Math.Cos(angle) + dy * Math.Sin(angle), -dx * Math.Sin(angle) + dy * Math.Cos(angle));
        }

        public bool IsNearContour(Point hostPoint, ViewportImageGeometry viewportGeometry, double tolerance)
        {
            if (!double.IsFinite(hostPoint.X) || !double.IsFinite(hostPoint.Y) || !double.IsFinite(tolerance) || tolerance < 0) return false;
            for (int index = 0; index < _cornersImage.Length; index++)
            {
                Point start = viewportGeometry.ImagePointToHostPoint(_cornersImage[index].X, _cornersImage[index].Y);
                Point end = viewportGeometry.ImagePointToHostPoint(_cornersImage[(index + 1) % _cornersImage.Length].X, _cornersImage[(index + 1) % _cornersImage.Length].Y);
                if (DistanceToSegment(hostPoint, start, end) <= tolerance) return true;
            }
            return false;
        }

        public Point LocalToImage(Point localPoint)
        {
            double angle = RotationDegrees * (Math.PI / 180.0);
            return new Point(CenterImage.X + localPoint.X * Math.Cos(angle) - localPoint.Y * Math.Sin(angle), CenterImage.Y + localPoint.X * Math.Sin(angle) + localPoint.Y * Math.Cos(angle));
        }

        private static double DistanceToSegment(Point point, Point start, Point end)
        {
            Vector segment = end - start;
            double lengthSquared = segment.LengthSquared;
            if (!double.IsFinite(lengthSquared) || lengthSquared <= 0) return (point - start).Length;
            double position = Math.Clamp(Vector.Multiply(point - start, segment) / lengthSquared, 0.0, 1.0);
            return (point - (start + position * segment)).Length;
        }
    }
}