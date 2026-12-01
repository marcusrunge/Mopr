using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using System;
using System.Collections.Generic;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal enum EllipseInteractionMode
    { None, Move, Resize, Rotate }

    internal enum EllipseResizeHandle
    { North, South, East, West, NorthEast, NorthWest, SouthEast, SouthWest }

    internal sealed class EllipseHandleLayout
    {
        private readonly Dictionary<EllipseResizeHandle, Point> _resizeHandles;

        private EllipseHandleLayout(Dictionary<EllipseResizeHandle, Point> resizeHandles, Point northHandle, Point rotationHandle)
        {
            _resizeHandles = resizeHandles;
            NorthHandle = northHandle;
            RotationHandle = rotationHandle;
        }

        public Point NorthHandle { get; }

        public IReadOnlyDictionary<EllipseResizeHandle, Point> ResizeHandles => _resizeHandles;

        public Point RotationHandle { get; }

        public static EllipseHandleLayout Create(EllipseOverlayGeometry ellipse, ViewportImageGeometry viewportGeometry, double rotationHandleGapDip = 22.0)
        {
            ArgumentNullException.ThrowIfNull(ellipse);
            if (!double.IsFinite(rotationHandleGapDip) || rotationHandleGapDip < 0) throw new ArgumentOutOfRangeException(nameof(rotationHandleGapDip), rotationHandleGapDip, "Rotation handle gap must be finite and non-negative.");

            Point Host(Point local)
            {
                Point image = ellipse.LocalToImage(local);
                return viewportGeometry.ImagePointToHostPoint(image.X, image.Y);
            }

            double halfWidth = ellipse.Width / 2.0, halfHeight = ellipse.Height / 2.0;
            Dictionary<EllipseResizeHandle, Point> handles = new()
            {
                [EllipseResizeHandle.North] = Host(new Point(0, -halfHeight)),
                [EllipseResizeHandle.South] = Host(new Point(0, halfHeight)),
                [EllipseResizeHandle.East] = Host(new Point(halfWidth, 0)),
                [EllipseResizeHandle.West] = Host(new Point(-halfWidth, 0)),
                [EllipseResizeHandle.NorthEast] = Host(new Point(halfWidth, -halfHeight)),
                [EllipseResizeHandle.NorthWest] = Host(new Point(-halfWidth, -halfHeight)),
                [EllipseResizeHandle.SouthEast] = Host(new Point(halfWidth, halfHeight)),
                [EllipseResizeHandle.SouthWest] = Host(new Point(-halfWidth, halfHeight))
            };

            Point northHandle = handles[EllipseResizeHandle.North];
            Point centerHost = viewportGeometry.ImagePointToHostPoint(ellipse.CenterImage.X, ellipse.CenterImage.Y);
            Vector outward = northHandle - centerHost;

            if (!double.IsFinite(outward.LengthSquared) || outward.LengthSquared <= 0) outward = new Vector(0, -1);
            outward.Normalize();

            Point rotationHandle = northHandle + outward * rotationHandleGapDip;
            return new EllipseHandleLayout(handles, northHandle, rotationHandle);
        }

        public bool TryHit(Point hostPoint, double tolerance, out EllipseInteractionMode mode, out EllipseResizeHandle resizeHandle)
        {
            mode = EllipseInteractionMode.None;
            resizeHandle = default;

            if (!double.IsFinite(hostPoint.X) || !double.IsFinite(hostPoint.Y) || !double.IsFinite(tolerance) || tolerance < 0) return false;

            if ((hostPoint - RotationHandle).Length <= tolerance)
            {
                mode = EllipseInteractionMode.Rotate;
                return true;
            }

            foreach (KeyValuePair<EllipseResizeHandle, Point> handle in _resizeHandles)
            {
                if ((hostPoint - handle.Value).Length > tolerance) continue;
                mode = EllipseInteractionMode.Resize;
                resizeHandle = handle.Key;
                return true;
            }

            return false;
        }
    }

    internal sealed class EllipseOverlayGeometry
    {
        internal const double MinimumDimension = 1.0;

        private const int ContourSegmentCount = 128;

        private EllipseOverlayGeometry(EllipseMeasurementData data)
        {
            EllipseMeasurementData validated = data.CreateValidatedCopy();
            CenterImage = new Point(validated.Center.X, validated.Center.Y);
            Width = validated.Width;
            Height = validated.Height;
            RotationDegrees = validated.RotationDegrees;
        }

        public Point CenterImage { get; }
        public double Height { get; }
        public double MajorAxisLength => Math.Max(Width, Height);
        public double MinorAxisLength => Math.Min(Width, Height);
        public double RotationDegrees { get; }
        public double Width { get; }

        public static EllipseOverlayGeometry Create(EllipseMeasurementData data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return new EllipseOverlayGeometry(data);
        }

        public bool ContainsImagePoint(Point imagePoint, double tolerance = 0)
        {
            if (!IsFinite(imagePoint) || !double.IsFinite(tolerance) || tolerance < 0) return false;

            Point local = ImageToLocal(imagePoint);
            double radiusX = Width / 2.0 + tolerance, radiusY = Height / 2.0 + tolerance;
            double normalizedDistance = Square(local.X / radiusX) + Square(local.Y / radiusY);
            return normalizedDistance <= 1.0;
        }

        public Point ImageToLocal(Point imagePoint)
        {
            double angle = RotationDegrees * (Math.PI / 180.0), dx = imagePoint.X - CenterImage.X, dy = imagePoint.Y - CenterImage.Y;
            return new Point(dx * Math.Cos(angle) + dy * Math.Sin(angle), -dx * Math.Sin(angle) + dy * Math.Cos(angle));
        }

        public bool IsNearContour(Point hostPoint, ViewportImageGeometry viewportGeometry, double tolerance)
        {
            if (!IsFinite(hostPoint) || !double.IsFinite(tolerance) || tolerance < 0) return false;

            Point previous = GetHostContourPoint(viewportGeometry, 0);

            // Measuring against short host-space segments keeps the hit tolerance in DIP and therefore stable across zoom, rotation and anisotropic image presentation.
            for (int index = 1; index <= ContourSegmentCount; index++)
            {
                double angle = 2.0 * Math.PI * index / ContourSegmentCount;
                Point current = GetHostContourPoint(viewportGeometry, angle);

                if (DistanceToSegment(hostPoint, previous, current) <= tolerance) return true;
                previous = current;
            }

            return false;
        }

        public Point LocalToImage(Point localPoint)
        {
            double angle = RotationDegrees * (Math.PI / 180.0);
            return new Point(CenterImage.X + localPoint.X * Math.Cos(angle) - localPoint.Y * Math.Sin(angle), CenterImage.Y + localPoint.X * Math.Sin(angle) + localPoint.Y * Math.Cos(angle));
        }

        public EllipseMeasurementData Move(Vector imageDelta)
        {
            if (!double.IsFinite(imageDelta.X) || !double.IsFinite(imageDelta.Y)) throw new ArgumentException("Ellipse move delta must be finite.", nameof(imageDelta));
            return CreateData(new Point(CenterImage.X + imageDelta.X, CenterImage.Y + imageDelta.Y), Width, Height, RotationDegrees);
        }

        public EllipseMeasurementData Resize(EllipseResizeHandle handle, Point imagePoint)
        {
            if (!Enum.IsDefined(handle)) throw new ArgumentOutOfRangeException(nameof(handle), handle, "Unsupported ellipse resize handle.");
            if (!IsFinite(imagePoint)) throw new ArgumentException("Ellipse resize point must be finite.", nameof(imagePoint));

            Point local = ImageToLocal(imagePoint);
            double left = -Width / 2.0, right = Width / 2.0, top = -Height / 2.0, bottom = Height / 2.0;
            bool west = handle is EllipseResizeHandle.West or EllipseResizeHandle.NorthWest or EllipseResizeHandle.SouthWest;
            bool east = handle is EllipseResizeHandle.East or EllipseResizeHandle.NorthEast or EllipseResizeHandle.SouthEast;
            bool north = handle is EllipseResizeHandle.North or EllipseResizeHandle.NorthEast or EllipseResizeHandle.NorthWest;
            bool south = handle is EllipseResizeHandle.South or EllipseResizeHandle.SouthEast or EllipseResizeHandle.SouthWest;

            if (west) left = Math.Min(local.X, right - MinimumDimension);
            else if (east) right = Math.Max(local.X, left + MinimumDimension);

            if (north) top = Math.Min(local.Y, bottom - MinimumDimension);
            else if (south) bottom = Math.Max(local.Y, top + MinimumDimension);

            Point localCenter = new((left + right) / 2.0, (top + bottom) / 2.0);
            Point center = LocalToImage(localCenter);
            return CreateData(center, right - left, bottom - top, RotationDegrees);
        }

        public EllipseMeasurementData Rotate(Point startVector, Point currentVector)
        {
            if (!IsFinite(startVector) || !IsFinite(currentVector)) throw new ArgumentException("Ellipse rotation vectors must be finite.");

            double startLengthSquared = Square(startVector.X) + Square(startVector.Y);
            double currentLengthSquared = Square(currentVector.X) + Square(currentVector.Y);
            if (startLengthSquared <= 0 || currentLengthSquared <= 0) throw new ArgumentException("Ellipse rotation vectors must have a non-zero length.");

            double start = Math.Atan2(startVector.Y, startVector.X), current = Math.Atan2(currentVector.Y, currentVector.X);
            double delta = (current - start) * (180.0 / Math.PI);
            return CreateData(CenterImage, Width, Height, EllipseMeasurementData.NormalizeRotationDegrees(RotationDegrees + delta));
        }

        private static EllipseMeasurementData CreateData(Point center, double width, double height, double rotation) => new EllipseMeasurementData
        {
            Center = new Point2D { X = center.X, Y = center.Y },
            Width = width,
            Height = height,
            RotationDegrees = rotation
        }.CreateValidatedCopy();

        private static double DistanceToSegment(Point point, Point start, Point end)
        {
            Vector segment = end - start;
            double lengthSquared = segment.LengthSquared;
            if (!double.IsFinite(lengthSquared) || lengthSquared <= 0) return (point - start).Length;

            double position = Math.Clamp(Vector.Multiply(point - start, segment) / lengthSquared, 0.0, 1.0);
            return (point - (start + position * segment)).Length;
        }

        private static bool IsFinite(Point point) => double.IsFinite(point.X) && double.IsFinite(point.Y);

        private static double Square(double value) => value * value;

        private Point GetHostContourPoint(ViewportImageGeometry viewportGeometry, double angle)
        {
            Point local = new(Width / 2.0 * Math.Cos(angle), Height / 2.0 * Math.Sin(angle));
            Point image = LocalToImage(local);
            return viewportGeometry.ImagePointToHostPoint(image.X, image.Y);
        }
    }
}