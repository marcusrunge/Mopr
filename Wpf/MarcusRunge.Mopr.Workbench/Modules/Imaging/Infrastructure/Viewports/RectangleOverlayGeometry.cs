using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal enum RectangleResizeHandle
    { North, South, East, West, NorthEast, NorthWest, SouthEast, SouthWest }

    internal enum RectangleInteractionMode
    { None, Move, Resize, Rotate }

    internal sealed class RectangleHandleLayout
    {
        private readonly Dictionary<RectangleResizeHandle, Point> _resizeHandles;

        private RectangleHandleLayout(Dictionary<RectangleResizeHandle, Point> resizeHandles, Point northHandle, Point rotationHandle)
        { _resizeHandles = resizeHandles; NorthHandle = northHandle; RotationHandle = rotationHandle; }

        public IReadOnlyDictionary<RectangleResizeHandle, Point> ResizeHandles => _resizeHandles;
        public Point NorthHandle { get; }
        public Point RotationHandle { get; }

        public static RectangleHandleLayout Create(RectangleOverlayGeometry rectangle, ViewportImageGeometry viewportGeometry, double rotationHandleGapDip = 22.0)
        {
            Point Host(Point local) { Point image = rectangle.LocalToImage(local); return viewportGeometry.ImagePointToHostPoint(image.X, image.Y); }
            double halfWidth = rectangle.Width / 2.0, halfHeight = rectangle.Height / 2.0;
            var handles = new Dictionary<RectangleResizeHandle, Point>
            {
                [RectangleResizeHandle.North] = Host(new Point(0, -halfHeight)),
                [RectangleResizeHandle.South] = Host(new Point(0, halfHeight)),
                [RectangleResizeHandle.East] = Host(new Point(halfWidth, 0)),
                [RectangleResizeHandle.West] = Host(new Point(-halfWidth, 0)),
                [RectangleResizeHandle.NorthEast] = Host(new Point(halfWidth, -halfHeight)),
                [RectangleResizeHandle.NorthWest] = Host(new Point(-halfWidth, -halfHeight)),
                [RectangleResizeHandle.SouthEast] = Host(new Point(halfWidth, halfHeight)),
                [RectangleResizeHandle.SouthWest] = Host(new Point(-halfWidth, halfHeight))
            };
            Point north = handles[RectangleResizeHandle.North];
            Vector outward = north - viewportGeometry.ImagePointToHostPoint(rectangle.CenterImage.X, rectangle.CenterImage.Y);
            if (outward.LengthSquared > 0) outward.Normalize(); else outward = new Vector(0, -1);
            return new RectangleHandleLayout(handles, north, north + outward * rotationHandleGapDip);
        }

        public bool TryHit(Point hostPoint, double tolerance, out RectangleInteractionMode mode, out RectangleResizeHandle resizeHandle)
        {
            double closestDistance = double.PositiveInfinity;
            RectangleResizeHandle closestHandle = default;
            foreach (var item in _resizeHandles)
            {
                double distance = Distance(hostPoint, item.Value);
                if (distance <= tolerance && distance < closestDistance) { closestDistance = distance; closestHandle = item.Key; }
            }
            if (double.IsFinite(closestDistance)) { mode = RectangleInteractionMode.Resize; resizeHandle = closestHandle; return true; }
            if (Distance(hostPoint, RotationHandle) <= tolerance) { mode = RectangleInteractionMode.Rotate; resizeHandle = default; return true; }
            mode = RectangleInteractionMode.None; resizeHandle = default; return false;
        }

        private static double Distance(Point first, Point second) => (first - second).Length;
    }

    internal sealed class RectangleOverlayGeometry
    {
        public const double MinimumDimension = 1.0;
        private readonly Point[] _cornersImage;

        private RectangleOverlayGeometry(Point centerImage, double width, double height, double rotationDegrees)
        {
            CenterImage = centerImage; Width = width; Height = height; RotationDegrees = rotationDegrees;
            double halfWidth = width / 2.0, halfHeight = height / 2.0;
            _cornersImage = [LocalToImage(new Point(-halfWidth, -halfHeight)), LocalToImage(new Point(halfWidth, -halfHeight)), LocalToImage(new Point(halfWidth, halfHeight)), LocalToImage(new Point(-halfWidth, halfHeight))];
            foreach (Point corner in _cornersImage) if (!double.IsFinite(corner.X) || !double.IsFinite(corner.Y)) throw new ArgumentException("Rectangle corners must have finite image coordinates.");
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

        public RectangleMeasurementData ToData() => new() { Center = new Point2D { X = CenterImage.X, Y = CenterImage.Y }, Width = Width, Height = Height, RotationDegrees = RotationDegrees };

        public Point ImageToLocal(Point imagePoint)
        {
            double angle = RotationDegrees * (Math.PI / 180.0), dx = imagePoint.X - CenterImage.X, dy = imagePoint.Y - CenterImage.Y;
            return new Point(dx * Math.Cos(angle) + dy * Math.Sin(angle), -dx * Math.Sin(angle) + dy * Math.Cos(angle));
        }

        public bool ContainsImagePoint(Point imagePoint, double tolerance = 0)
        { Point local = ImageToLocal(imagePoint); return Math.Abs(local.X) <= Width / 2.0 + tolerance && Math.Abs(local.Y) <= Height / 2.0 + tolerance; }

        public bool IsNearContour(Point hostPoint, ViewportImageGeometry viewportGeometry, double tolerance)
        {
            if (!double.IsFinite(hostPoint.X) || !double.IsFinite(hostPoint.Y) || !double.IsFinite(tolerance) || tolerance < 0) return false;
            for (int index = 0; index < _cornersImage.Length; index++) if (DistanceToSegment(hostPoint, viewportGeometry.ImagePointToHostPoint(_cornersImage[index].X, _cornersImage[index].Y), viewportGeometry.ImagePointToHostPoint(_cornersImage[(index + 1) % _cornersImage.Length].X, _cornersImage[(index + 1) % _cornersImage.Length].Y)) <= tolerance) return true;
            return false;
        }

        public RectangleMeasurementData Move(Vector imageDelta) => CreateData(new Point(CenterImage.X + imageDelta.X, CenterImage.Y + imageDelta.Y), Width, Height, RotationDegrees);

        public RectangleMeasurementData Resize(RectangleResizeHandle handle, Point imagePoint)
        {
            Point local = ImageToLocal(imagePoint);
            double left = -Width / 2.0, right = Width / 2.0, top = -Height / 2.0, bottom = Height / 2.0;
            bool west = handle is RectangleResizeHandle.West or RectangleResizeHandle.NorthWest or RectangleResizeHandle.SouthWest;
            bool east = handle is RectangleResizeHandle.East or RectangleResizeHandle.NorthEast or RectangleResizeHandle.SouthEast;
            bool north = handle is RectangleResizeHandle.North or RectangleResizeHandle.NorthEast or RectangleResizeHandle.NorthWest;
            bool south = handle is RectangleResizeHandle.South or RectangleResizeHandle.SouthEast or RectangleResizeHandle.SouthWest;
            if (west) left = Math.Min(local.X, right - MinimumDimension); else if (east) right = Math.Max(local.X, left + MinimumDimension);
            if (north) top = Math.Min(local.Y, bottom - MinimumDimension); else if (south) bottom = Math.Max(local.Y, top + MinimumDimension);
            Point localCenter = new((left + right) / 2.0, (top + bottom) / 2.0);
            Point center = LocalToImage(localCenter);
            return CreateData(center, right - left, bottom - top, RotationDegrees);
        }

        public RectangleMeasurementData Rotate(Point startVector, Point currentVector)
        {
            double start = Math.Atan2(startVector.Y, startVector.X), current = Math.Atan2(currentVector.Y, currentVector.X);
            double delta = (current - start) * (180.0 / Math.PI);
            return CreateData(CenterImage, Width, Height, RectangleMeasurementData.NormalizeRotationDegrees(RotationDegrees + delta));
        }

        public Point LocalToImage(Point localPoint)
        {
            double angle = RotationDegrees * (Math.PI / 180.0);
            return new Point(CenterImage.X + localPoint.X * Math.Cos(angle) - localPoint.Y * Math.Sin(angle), CenterImage.Y + localPoint.X * Math.Sin(angle) + localPoint.Y * Math.Cos(angle));
        }

        private static RectangleMeasurementData CreateData(Point center, double width, double height, double rotation) => new RectangleMeasurementData { Center = new Point2D { X = center.X, Y = center.Y }, Width = width, Height = height, RotationDegrees = rotation }.CreateValidatedCopy();

        private static double DistanceToSegment(Point point, Point start, Point end)
        {
            Vector segment = end - start; double lengthSquared = segment.LengthSquared;
            if (!double.IsFinite(lengthSquared) || lengthSquared <= 0) return (point - start).Length;
            double position = Math.Clamp(Vector.Multiply(point - start, segment) / lengthSquared, 0.0, 1.0);
            return (point - (start + position * segment)).Length;
        }
    }
}