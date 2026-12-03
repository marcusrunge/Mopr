using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Views.Viewports
{
    public sealed class MeasurementOverlayControl : Canvas
    {
        public static readonly DependencyProperty TileProperty = DependencyProperty.Register(nameof(Tile), typeof(ViewportTileViewModel), typeof(MeasurementOverlayControl), new PropertyMetadata(null, OnTileChanged));

        private readonly HashSet<ViewportMeasurementViewModel> _attachedMeasurementItems = [];
        private readonly HashSet<ViewportMeasurementViewModel> _subscribedMeasurements = [];
        private ViewportMeasurementViewModel? _attachedActiveDraft;
        private ObservableCollection<ViewportMeasurementViewModel>? _attachedMeasurements;

        public MeasurementOverlayControl()
        {
            IsHitTestVisible = false;
            Visibility = Visibility.Visible;
            SizeChanged += OnSizeChanged;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        public ViewportTileViewModel? Tile
        {
            get => (ViewportTileViewModel?)GetValue(TileProperty);
            set => SetValue(TileProperty, value);
        }

        private static Point GetEllipseHostPoint(EllipseOverlayGeometry ellipse, ViewportImageGeometry viewportGeometry, double angle)
        {
            Point localPoint = new(ellipse.Width / 2.0 * Math.Cos(angle), ellipse.Height / 2.0 * Math.Sin(angle));
            Point imagePoint = ellipse.LocalToImage(localPoint);
            return viewportGeometry.ImagePointToHostPoint(imagePoint.X, imagePoint.Y);
        }

        private static void OnTileChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
        {
            if (dependencyObject is not MeasurementOverlayControl overlay) return;
            overlay.DetachTile(e.OldValue as ViewportTileViewModel);
            overlay.AttachTile(e.NewValue as ViewportTileViewModel);
            overlay.UpdateOverlay();
        }

        private void AttachActiveDraft(ViewportMeasurementViewModel? draft)
        {
            if (ReferenceEquals(_attachedActiveDraft, draft)) return;
            DetachActiveDraft();
            _attachedActiveDraft = draft;
            if (_attachedActiveDraft is not null) SubscribeMeasurement(_attachedActiveDraft);
        }

        private void AttachMeasurements(ObservableCollection<ViewportMeasurementViewModel>? measurements)
        {
            if (!ReferenceEquals(_attachedMeasurements, measurements))
            {
                _attachedMeasurements?.CollectionChanged -= OnMeasurementsCollectionChanged;
                var previousMeasurements = new List<ViewportMeasurementViewModel>(_attachedMeasurementItems);
                _attachedMeasurementItems.Clear();
                foreach (ViewportMeasurementViewModel measurement in previousMeasurements) UnsubscribeIfDetached(measurement);
                _attachedMeasurements = measurements;
                _attachedMeasurements?.CollectionChanged += OnMeasurementsCollectionChanged;
            }

            SynchronizeMeasurementSubscriptions();
        }

        private void AttachTile(ViewportTileViewModel? tile)
        {
            if (tile is null) return;
            tile.PropertyChanged -= OnTilePropertyChanged;
            tile.PropertyChanged += OnTilePropertyChanged;
            AttachMeasurements(tile.Measurements);
            AttachActiveDraft(tile.ActiveMeasurementDraft);
        }

        private void DetachActiveDraft()
        {
            if (_attachedActiveDraft is not ViewportMeasurementViewModel draft) return;
            _attachedActiveDraft = null;
            UnsubscribeIfDetached(draft);
        }

        private void DetachMeasurements()
        {
            _attachedMeasurements?.CollectionChanged -= OnMeasurementsCollectionChanged;
            var previousMeasurements = new List<ViewportMeasurementViewModel>(_attachedMeasurementItems);
            _attachedMeasurementItems.Clear();
            foreach (ViewportMeasurementViewModel measurement in previousMeasurements) UnsubscribeIfDetached(measurement);
            _attachedMeasurements = null;
        }

        private void DetachTile(ViewportTileViewModel? tile)
        {
            if (tile is null) return;
            tile.PropertyChanged -= OnTilePropertyChanged;
            DetachMeasurements();
            DetachActiveDraft();
        }

        private AngleOverlayArc? DrawAngleArc(Point point1, Point vertex, Point point2, AngleMeasurementMode mode, bool isSelected)
        {
            if (!AngleOverlayGeometry.TryCreate(point1, vertex, point2, mode, out AngleOverlayArc arc)) return null;
            Children.Add(new Path { Data = arc.Geometry, Stroke = GetAngleBrush(mode), StrokeThickness = isSelected ? 2.5 : 1.5, SnapsToDevicePixels = true });
            return arc;
        }

        private void DrawEditHandle(Point point, double size, Brush brush, bool isRotation)
        {
            Shape handle = isRotation ? new Ellipse { Width = size, Height = size } : new Rectangle { Width = size, Height = size };
            handle.Stroke = Brushes.White;
            handle.StrokeThickness = 1.0;
            handle.Fill = brush;
            SetLeft(handle, point.X - size / 2.0);
            SetTop(handle, point.Y - size / 2.0);
            Children.Add(handle);
        }

        private void DrawEllipse(EllipseOverlayGeometry ellipse, ViewportImageGeometry viewportGeometry, bool isDraft, bool isSelected, string? labelText = null)
        {
            const int segmentCount = 128;
            StreamGeometry geometry = new();

            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(GetEllipseHostPoint(ellipse, viewportGeometry, 0), isFilled: false, isClosed: true);
                for (int index = 1; index < segmentCount; index++)
                {
                    double angle = 2.0 * Math.PI * index / segmentCount;
                    context.LineTo(GetEllipseHostPoint(ellipse, viewportGeometry, angle), isStroked: true, isSmoothJoin: true);
                }
            }

            geometry.Freeze();

            Brush brush = GetAngleBrush(AngleMeasurementMode.Inner);
            Path contour = new() { Data = geometry, Stroke = brush, StrokeThickness = isSelected ? 2.5 : 1.5, SnapsToDevicePixels = true, IsHitTestVisible = false };
            if (isDraft) contour.StrokeDashArray = [4, 3];
            Children.Add(contour);
            if (isDraft) return;

            if (!string.IsNullOrWhiteSpace(labelText))
            {
                Point labelImage = ellipse.LocalToImage(new Point(ellipse.Width / 2.0, -ellipse.Height / 2.0));
                DrawLabel(labelText, viewportGeometry.ImagePointToHostPoint(labelImage.X, labelImage.Y), brush);
            }

            if (!isSelected) return;

            EllipseHandleLayout handles = EllipseHandleLayout.Create(ellipse, viewportGeometry);
            Point center = viewportGeometry.ImagePointToHostPoint(ellipse.CenterImage.X, ellipse.CenterImage.Y);
            DrawEllipseCenterAnchor(center, brush);
            DrawLine(handles.NorthHandle, handles.RotationHandle, isDraft: false, isSelected: true, AngleMeasurementMode.Inner);
            foreach (Point handle in handles.ResizeHandles.Values) DrawEditHandle(handle, 8.0, brush, isRotation: false);
            DrawEditHandle(handles.RotationHandle, 10.0, brush, isRotation: true);
        }

        private void DrawEllipseCenterAnchor(Point center, Brush brush)
        {
            const double size = 6.0;
            var marker = new Ellipse { Width = size, Height = size, Stroke = brush, StrokeThickness = 1.5, Fill = Brushes.Transparent, IsHitTestVisible = false };
            SetLeft(marker, center.X - size / 2.0);
            SetTop(marker, center.Y - size / 2.0);
            Children.Add(marker);
        }

        private void DrawLabel(string text, Point startPoint, Point endPoint, Brush accentBrush) => DrawLabel(text, new Point((startPoint.X + endPoint.X) / 2.0 + 8.0, (startPoint.Y + endPoint.Y) / 2.0 - 22.0), accentBrush);

        private void DrawLabel(string text, Point anchorPoint, Brush accentBrush, bool centerOnAnchor = false)
        {
            var textBlock = new TextBlock { Text = text, Foreground = new SolidColorBrush(Color.FromRgb(0xDD, 0xE5, 0xEC)), FontSize = 11, FontWeight = FontWeights.SemiBold };
            var border = new Border { Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x10, 0x16, 0x1C)), BorderBrush = accentBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 2, 5, 2), Child = textBlock };
            if (centerOnAnchor) border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Point position = centerOnAnchor ? new Point(anchorPoint.X - border.DesiredSize.Width / 2.0, anchorPoint.Y - border.DesiredSize.Height / 2.0) : new Point(anchorPoint.X + 8.0, anchorPoint.Y - 22.0);
            DrawLabelAt(border, position);
            Children.Add(border);
        }

        private void DrawLabelAt(Border border, Point position)
        {
            border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            SetLeft(border, Math.Clamp(position.X, 0.0, Math.Max(0.0, ActualWidth - border.DesiredSize.Width)));
            SetTop(border, Math.Clamp(position.Y, 0.0, Math.Max(0.0, ActualHeight - border.DesiredSize.Height)));
        }

        private void DrawLine(Point startPoint, Point endPoint, bool isDraft, bool isSelected, AngleMeasurementMode mode)
        {
            var line = new Line { X1 = startPoint.X, Y1 = startPoint.Y, X2 = endPoint.X, Y2 = endPoint.Y, Stroke = GetAngleBrush(mode), StrokeThickness = isSelected ? 2.5 : 1.5, SnapsToDevicePixels = true };
            if (isDraft) line.StrokeDashArray = [4, 3];
            Children.Add(line);
        }

        private void DrawMarker(Point point, bool isSelected, AngleMeasurementMode mode)
        {
            double size = isSelected ? 10.0 : 8.0, halfSize = size / 2.0;
            var angleBrush = (SolidColorBrush)GetAngleBrush(mode);
            var marker = new Ellipse { Width = size, Height = size, Stroke = angleBrush, StrokeThickness = isSelected ? 2.0 : 1.5, Fill = new SolidColorBrush(Color.FromArgb(0x26, angleBrush.Color.R, angleBrush.Color.G, angleBrush.Color.B)), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new TranslateTransform(-halfSize, -halfSize), IsHitTestVisible = false };
            SetLeft(marker, point.X);
            SetTop(marker, point.Y);
            Children.Add(marker);
        }

        private void DrawPolygon(IReadOnlyList<Point2D> points, bool isClosed, bool isDraft, bool isSelected, string? labelText = null)
        {
            if (points.Count == 0 || !TryCreateViewportGeometry(out ViewportImageGeometry viewportGeometry)) return;

            Point[] hostPoints = [.. points.Select(point => viewportGeometry.ImagePointToHostPoint(point.X, point.Y))];
            StreamGeometry geometry = new();

            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(hostPoints[0], isFilled: isClosed, isClosed: isClosed);
                for (int index = 1; index < hostPoints.Length; index++) context.LineTo(hostPoints[index], isStroked: true, isSmoothJoin: true);
            }

            geometry.Freeze();

            Brush brush = GetAngleBrush(AngleMeasurementMode.Inner);
            Brush fill = isClosed ? new SolidColorBrush(Color.FromArgb(isSelected ? (byte)56 : (byte)36, 0, 170, 255)) : Brushes.Transparent;
            DoubleCollection? dashArray = isDraft ? [4, 3] : null;
            Path contour = new() { Data = geometry, Stroke = brush, StrokeThickness = isSelected ? 2.5 : isDraft ? 1.5 : 2.0, Fill = fill, StrokeDashArray = dashArray, SnapsToDevicePixels = true, IsHitTestVisible = false };

            Children.Add(contour);

            if (isDraft || isSelected)
            {
                foreach (Point hostPoint in hostPoints) DrawMarker(hostPoint, isSelected, AngleMeasurementMode.Inner);
            }

            if (isDraft || string.IsNullOrWhiteSpace(labelText)) return;

            Point labelAnchor = hostPoints.OrderBy(point => point.Y).ThenBy(point => point.X).First();
            DrawLabel(labelText, labelAnchor, brush);
        }

        private void DrawRectangle(RectangleOverlayGeometry rectangle, ViewportImageGeometry viewportGeometry, bool isDraft, bool isSelected, string? labelText = null)
        {
            IReadOnlyList<Point> corners = rectangle.CornersImage;

            for (int index = 0; index < corners.Count; index++)
            {
                Point start = viewportGeometry.ImagePointToHostPoint(corners[index].X, corners[index].Y);
                Point end = viewportGeometry.ImagePointToHostPoint(corners[(index + 1) % corners.Count].X, corners[(index + 1) % corners.Count].Y);
                DrawLine(start, end, isDraft, isSelected, AngleMeasurementMode.Inner);
            }

            if (isDraft) return;
            if (!string.IsNullOrWhiteSpace(labelText)) DrawRectangleLabel(rectangle, viewportGeometry, labelText);

            if (isSelected)
            {
                Point center = viewportGeometry.ImagePointToHostPoint(rectangle.CenterImage.X, rectangle.CenterImage.Y);
                DrawRectangleCenterAnchor(center, GetAngleBrush(AngleMeasurementMode.Inner));
                DrawRectangleHandles(rectangle, viewportGeometry);
            }
        }

        private void DrawRectangleCenterAnchor(Point center, Brush brush)
        {
            var anchor = new Ellipse { Width = 9, Height = 9, Stroke = Brushes.White, StrokeThickness = 1.5, Fill = brush, SnapsToDevicePixels = true };
            SetLeft(anchor, center.X - anchor.Width / 2.0);
            SetTop(anchor, center.Y - anchor.Height / 2.0);
            Children.Add(anchor);
        }

        private void DrawRectangleHandles(RectangleOverlayGeometry rectangle, ViewportImageGeometry viewportGeometry)
        {
            RectangleHandleLayout layout = RectangleHandleLayout.Create(rectangle, viewportGeometry);
            Point north = layout.NorthHandle, rotation = layout.RotationHandle;
            Brush brush = GetAngleBrush(AngleMeasurementMode.Inner);
            Children.Add(new Line { X1 = north.X, Y1 = north.Y, X2 = rotation.X, Y2 = rotation.Y, Stroke = brush, StrokeThickness = 1.5, SnapsToDevicePixels = true });
            foreach (Point point in layout.ResizeHandles.Values) DrawEditHandle(point, 7.0, brush, isRotation: false);
            DrawEditHandle(rotation, 8.0, brush, isRotation: true);
        }

        private void DrawRectangleLabel(RectangleOverlayGeometry rectangle, ViewportImageGeometry viewportGeometry, string text)
        {
            Brush brush = GetAngleBrush(AngleMeasurementMode.Inner);
            var textBlock = new TextBlock { Text = text, Foreground = new SolidColorBrush(Color.FromRgb(0xDD, 0xE5, 0xEC)), FontSize = 10, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            var border = new Border { Background = new SolidColorBrush(Color.FromArgb(0xE8, 0x10, 0x16, 0x1C)), BorderBrush = brush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 2, 5, 2), MaxWidth = Math.Max(0, ActualWidth - 16), Child = textBlock };
            border.Measure(new Size(Math.Max(0, ActualWidth - 16), double.PositiveInfinity));

            double width = border.DesiredSize.Width, height = border.DesiredSize.Height;
            Point center = viewportGeometry.ImagePointToHostPoint(rectangle.CenterImage.X, rectangle.CenterImage.Y);
            Point[] corners = [.. rectangle.CornersImage.Select(point => viewportGeometry.ImagePointToHostPoint(point.X, point.Y))];
            RectangleHandleLayout handles = RectangleHandleLayout.Create(rectangle, viewportGeometry);
            Point[] handlePoints = [.. handles.ResizeHandles.Values, handles.RotationHandle];
            const double gap = 10.0, handleHalfSize = 5.0;

            if (width > ActualWidth || height > ActualHeight) return;

            foreach (Point corner in corners)
            {
                double outsideX = corner.X >= center.X ? corner.X + gap : corner.X - width - gap;
                double outsideY = corner.Y >= center.Y ? corner.Y + gap : corner.Y - height - gap;
                (double Left, double Top)[] positions = [(outsideX, outsideY), (corner.X - width / 2.0, corner.Y - height - gap), (corner.X - width / 2.0, corner.Y + gap), (corner.X - width - gap, corner.Y - height / 2.0), (corner.X + gap, corner.Y - height / 2.0)];

                foreach ((double proposedLeft, double proposedTop) in positions)
                {
                    double left = Math.Clamp(proposedLeft, 0, ActualWidth - width), top = Math.Clamp(proposedTop, 0, ActualHeight - height);
                    var candidate = new Rect(left, top, width, height);
                    if (handlePoints.Any(point => candidate.IntersectsWith(new Rect(point.X - handleHalfSize, point.Y - handleHalfSize, handleHalfSize * 2, handleHalfSize * 2)))) continue;
                    SetLeft(border, candidate.Left);
                    SetTop(border, candidate.Top);
                    Children.Add(border);
                    return;
                }
            }

            double maxLeft = ActualWidth - width, maxTop = ActualHeight - height, nearestDistance = double.PositiveInfinity;
            Rect? nearestCandidate = null;

            for (double top = 0; ; top = Math.Min(top + 12.0, maxTop))
            {
                for (double left = 0; ; left = Math.Min(left + 12.0, maxLeft))
                {
                    var candidate = new Rect(left, top, width, height);

                    if (!handlePoints.Any(point => candidate.IntersectsWith(new Rect(point.X - handleHalfSize, point.Y - handleHalfSize, handleHalfSize * 2, handleHalfSize * 2))))
                    {
                        Point labelCenter = new(candidate.Left + candidate.Width / 2.0, candidate.Top + candidate.Height / 2.0);
                        double distance = corners.Min(corner => (corner - labelCenter).LengthSquared);
                        if (distance < nearestDistance) { nearestDistance = distance; nearestCandidate = candidate; }
                    }

                    if (left >= maxLeft) break;
                }

                if (top >= maxTop) break;
            }

            if (nearestCandidate is not Rect nearest) return;

            SetLeft(border, nearest.Left);
            SetTop(border, nearest.Top);
            Children.Add(border);
        }

        private Brush GetAngleBrush(AngleMeasurementMode mode) => (Brush)FindResource(mode == AngleMeasurementMode.Reflex ? "MeasurementReflexAngleBrush" : "MeasurementInnerAngleBrush");

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            AttachTile(Tile);
            UpdateOverlay();
        }

        private void OnMeasurementPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(e.PropertyName))
            {
                UpdateOverlay();
                return;
            }

            if (e.PropertyName is nameof(ViewportMeasurementViewModel.Point1ImageX)
                or nameof(ViewportMeasurementViewModel.Point1ImageY)
                or nameof(ViewportMeasurementViewModel.VertexImageX)
                or nameof(ViewportMeasurementViewModel.VertexImageY)
                or nameof(ViewportMeasurementViewModel.Point2ImageX)
                or nameof(ViewportMeasurementViewModel.Point2ImageY)
                or nameof(ViewportMeasurementViewModel.PreviewPointImageX)
                or nameof(ViewportMeasurementViewModel.PreviewPointImageY)
                or nameof(ViewportMeasurementViewModel.IsComplete)
                or nameof(ViewportMeasurementViewModel.IsSelected)
                or nameof(ViewportMeasurementViewModel.EllipseData)
                or nameof(ViewportMeasurementViewModel.EllipseOverlayLabelText)
                or nameof(ViewportMeasurementViewModel.RectangleData)
                or nameof(ViewportMeasurementViewModel.RectangleOverlayLabelText)
                or nameof(ViewportMeasurementViewModel.PolygonData)
                or nameof(ViewportMeasurementViewModel.PolygonSummaryText)
                or nameof(ViewportMeasurementViewModel.FreehandData)
                or nameof(ViewportMeasurementViewModel.FreehandDraftPoints)
                or nameof(ViewportMeasurementViewModel.FreehandSummaryText)
                or nameof(ViewportMeasurementViewModel.LabelText))
            {
                UpdateOverlay();
            }
        }

        private void OnMeasurementsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            AttachMeasurements(Tile?.Measurements);
            UpdateOverlay();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e) => UpdateOverlay();

        private void OnTilePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ViewportTileViewModel.ActiveMeasurementDraft))
            {
                AttachActiveDraft(Tile?.ActiveMeasurementDraft);
                UpdateOverlay();
                return;
            }

            if (e.PropertyName == nameof(ViewportTileViewModel.Measurements))
            {
                AttachMeasurements(Tile?.Measurements);
                UpdateOverlay();
                return;
            }

            if (e.PropertyName is nameof(ViewportTileViewModel.SelectedMeasurement)
                or nameof(ViewportTileViewModel.CurrentImage)
                or nameof(ViewportTileViewModel.CurrentDicomFrame)
                or nameof(ViewportTileViewModel.CurrentFilePath)
                or nameof(ViewportTileViewModel.ZoomFactor)
                or nameof(ViewportTileViewModel.PanOffsetX)
                or nameof(ViewportTileViewModel.PanOffsetY)
                or nameof(ViewportTileViewModel.Rotation)
                or nameof(ViewportTileViewModel.IsFlippedHorizontally)
                or nameof(ViewportTileViewModel.IsFlippedVertically))
            {
                UpdateOverlay();
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e) => DetachTile(Tile);

        private void SubscribeMeasurement(ViewportMeasurementViewModel measurement)
        {
            if (_subscribedMeasurements.Add(measurement)) measurement.PropertyChanged += OnMeasurementPropertyChanged;
        }

        private void SynchronizeMeasurementSubscriptions()
        {
            var currentMeasurements = _attachedMeasurements is null ? [] : new HashSet<ViewportMeasurementViewModel>(_attachedMeasurements);
            var removedMeasurements = new List<ViewportMeasurementViewModel>();

            foreach (ViewportMeasurementViewModel measurement in _attachedMeasurementItems)
            {
                if (!currentMeasurements.Contains(measurement)) removedMeasurements.Add(measurement);
            }

            foreach (ViewportMeasurementViewModel measurement in removedMeasurements)
            {
                _attachedMeasurementItems.Remove(measurement);
                UnsubscribeIfDetached(measurement);
            }

            foreach (ViewportMeasurementViewModel measurement in currentMeasurements)
            {
                if (_attachedMeasurementItems.Add(measurement)) SubscribeMeasurement(measurement);
            }
        }

        private bool TryConvertImagePointToHostPosition(double imageX, double imageY, out Point position)
        {
            position = default;
            if (!ViewportImageGeometryCalculator.TryCreate(Tile?.CurrentDicomFrame, this, Tile?.ZoomFactor ?? ViewportImageGeometryCalculator.DefaultZoomFactor, Tile?.PanOffsetX ?? 0.0, Tile?.PanOffsetY ?? 0.0, Tile?.Rotation ?? ViewportRotation.None, Tile?.IsFlippedHorizontally ?? false, Tile?.IsFlippedVertically ?? false, out ViewportImageGeometry geometry)) return false;
            if (!geometry.ContainsImagePoint(imageX, imageY)) return false;
            position = geometry.ImagePointToHostPoint(imageX, imageY);
            return true;
        }

        private bool TryCreateViewportGeometry(out ViewportImageGeometry geometry)
        {
            geometry = default;
            return ViewportImageGeometryCalculator.TryCreate(Tile?.CurrentDicomFrame, this, Tile?.ZoomFactor ?? ViewportImageGeometryCalculator.DefaultZoomFactor, Tile?.PanOffsetX ?? 0.0, Tile?.PanOffsetY ?? 0.0, Tile?.Rotation ?? ViewportRotation.None, Tile?.IsFlippedHorizontally ?? false, Tile?.IsFlippedVertically ?? false, out geometry) && geometry.Placement.IsValid;
        }

        private void DrawAnnotation(ViewportMeasurementViewModel measurement)
        {
            if (string.IsNullOrWhiteSpace(measurement.AnnotationText) || !TryConvertImagePointToHostPosition(measurement.AnnotationImageX, measurement.AnnotationImageY, out Point anchor)) return;
            Brush brush = measurement.IsSelected ? Brushes.Gold : Brushes.DeepSkyBlue;
            var text = new TextBlock { Text = measurement.AnnotationText, Foreground = Brushes.White, FontSize = 13.0, TextWrapping = TextWrapping.Wrap, MaxWidth = AnnotationOverlayGeometry.MaximumLabelWidth - AnnotationOverlayGeometry.TextHorizontalPadding * 2.0, IsHitTestVisible = false };
            text.Measure(new Size(text.MaxWidth, double.PositiveInfinity));
            AnnotationOverlayGeometry geometry = AnnotationOverlayGeometry.Create(anchor, text.DesiredSize, new Size(ActualWidth, ActualHeight));
            DrawLine(anchor, new Point(geometry.LabelBounds.Left, geometry.LabelBounds.Bottom), isDraft: false, measurement.IsSelected, AngleMeasurementMode.Inner);
            var marker = new Ellipse { Width = AnnotationOverlayGeometry.MarkerRadius * 2.0, Height = AnnotationOverlayGeometry.MarkerRadius * 2.0, Stroke = brush, StrokeThickness = measurement.IsSelected ? 2.5 : 1.5, Fill = Brushes.Transparent, IsHitTestVisible = false };
            SetLeft(marker, anchor.X - AnnotationOverlayGeometry.MarkerRadius); SetTop(marker, anchor.Y - AnnotationOverlayGeometry.MarkerRadius); Children.Add(marker);
            var border = new Border { Child = text, Padding = new Thickness(AnnotationOverlayGeometry.TextHorizontalPadding, AnnotationOverlayGeometry.TextVerticalPadding, AnnotationOverlayGeometry.TextHorizontalPadding, AnnotationOverlayGeometry.TextVerticalPadding), Background = new SolidColorBrush(Color.FromArgb(220, 16, 22, 28)), BorderBrush = brush, BorderThickness = new Thickness(measurement.IsSelected ? 2.0 : 1.0), CornerRadius = new CornerRadius(3.0), IsHitTestVisible = false };
            SetLeft(border, geometry.LabelOrigin.X); SetTop(border, geometry.LabelOrigin.Y); Children.Add(border);
        }

        private bool TryDrawCompletedMeasurement(ViewportMeasurementViewModel measurement)
        {
            if (measurement.MeasurementType == MeasurementType.Annotation) { DrawAnnotation(measurement); return true; }
            if (!measurement.IsComplete) return false;

            if (measurement.MeasurementType == MeasurementType.Freehand)
            {
                if (measurement.FreehandData is not { } freehandData) return false;
                DrawPolygon([.. freehandData.Points], isClosed: true, isDraft: false, isSelected: measurement.IsSelected, labelText: measurement.FreehandSummaryText);
                return true;
            }

            if (measurement.MeasurementType == MeasurementType.Polygon)
            {
                if (measurement.PolygonData is not { } polygonData) return false;
                DrawPolygon([.. polygonData.Points], isClosed: true, isDraft: false, isSelected: measurement.IsSelected, labelText: measurement.PolygonSummaryText);
                return true;
            }

            if (measurement.MeasurementType == MeasurementType.Ellipse)
            {
                if (measurement.EllipseData is not { } ellipseData || !TryCreateViewportGeometry(out ViewportImageGeometry ellipseViewportGeometry)) return false;
                DrawEllipse(EllipseOverlayGeometry.Create(ellipseData), ellipseViewportGeometry, isDraft: false, measurement.IsSelected, measurement.EllipseOverlayLabelText);
                return true;
            }

            if (measurement.MeasurementType == MeasurementType.Rectangle)
            {
                if (measurement.RectangleData is not { } rectangleData || !TryCreateViewportGeometry(out ViewportImageGeometry viewportGeometry)) return false;
                DrawRectangle(RectangleOverlayGeometry.Create(rectangleData), viewportGeometry, isDraft: false, measurement.IsSelected, measurement.RectangleOverlayLabelText);
                return true;
            }

            if (!measurement.Point2ImageX.HasValue || !measurement.Point2ImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.Point1ImageX, measurement.Point1ImageY, out Point point1) || !TryConvertImagePointToHostPosition(measurement.Point2ImageX.Value, measurement.Point2ImageY.Value, out Point point2)) return false;

            if (measurement.MeasurementType == MeasurementType.Angle)
            {
                if (!measurement.VertexImageX.HasValue || !measurement.VertexImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.VertexImageX.Value, measurement.VertexImageY.Value, out Point vertex)) return false;

                DrawLine(point1, vertex, isDraft: false, measurement.IsSelected, measurement.AngleMode);
                DrawLine(vertex, point2, isDraft: false, measurement.IsSelected, measurement.AngleMode);

                AngleOverlayArc? arc = DrawAngleArc(point1, vertex, point2, measurement.AngleMode, measurement.IsSelected);

                DrawMarker(point1, measurement.IsSelected, measurement.AngleMode);
                DrawMarker(vertex, measurement.IsSelected, measurement.AngleMode);
                DrawMarker(point2, measurement.IsSelected, measurement.AngleMode);

                if (!string.IsNullOrWhiteSpace(measurement.LabelText))
                {
                    if (measurement.AngleMode == AngleMeasurementMode.Reflex && arc.HasValue) DrawLabel(measurement.LabelText, arc.Value.LabelPosition, GetAngleBrush(measurement.AngleMode), centerOnAnchor: true);
                    else DrawLabel(measurement.LabelText, vertex, GetAngleBrush(measurement.AngleMode));
                }

                return true;
            }

            DrawLine(point1, point2, isDraft: false, measurement.IsSelected, AngleMeasurementMode.Inner);
            DrawMarker(point1, measurement.IsSelected, AngleMeasurementMode.Inner);
            DrawMarker(point2, measurement.IsSelected, AngleMeasurementMode.Inner);
            if (!string.IsNullOrWhiteSpace(measurement.LabelText)) DrawLabel(measurement.LabelText, point1, point2, GetAngleBrush(AngleMeasurementMode.Inner));
            return true;
        }

        private bool TryDrawDraftMeasurement(ViewportMeasurementViewModel measurement)
        {
            if (measurement.MeasurementType == MeasurementType.Freehand)
            {
                List<Point2D> points = [.. measurement.FreehandDraftPoints.Select(point => new Point2D { X = point.X, Y = point.Y })];
                if (points.Count > 0) DrawPolygon(points, isClosed: false, isDraft: true, isSelected: false);
                return points.Count > 0;
            }

            if (measurement.MeasurementType == MeasurementType.Polygon)
            {
                List<Point2D> points = [.. measurement.PolygonDraftPoints.Select(point => new Point2D { X = point.X, Y = point.Y })];
                if (measurement.PreviewPointImageX.HasValue && measurement.PreviewPointImageY.HasValue) points.Add(new Point2D { X = measurement.PreviewPointImageX.Value, Y = measurement.PreviewPointImageY.Value });
                DrawPolygon(points, isClosed: measurement.PolygonDraftPoints.Count >= 3, isDraft: true, isSelected: false);
                return true;
            }

            if (measurement.IsComplete || !TryConvertImagePointToHostPosition(measurement.Point1ImageX, measurement.Point1ImageY, out Point point1)) return false;

            DrawMarker(point1, isSelected: false, measurement.AngleMode);

            if (measurement.MeasurementType == MeasurementType.Ellipse)
            {
                if (!measurement.PreviewPointImageX.HasValue || !measurement.PreviewPointImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.PreviewPointImageX.Value, measurement.PreviewPointImageY.Value, out Point previewPoint)) return true;

                double width = Math.Abs(measurement.PreviewPointImageX.Value - measurement.Point1ImageX), height = Math.Abs(measurement.PreviewPointImageY.Value - measurement.Point1ImageY);

                if (width > 0 && height > 0 && TryCreateViewportGeometry(out ViewportImageGeometry viewportGeometry))
                {
                    EllipseMeasurementData previewData = new() { Center = new Point2D { X = measurement.Point1ImageX / 2.0 + measurement.PreviewPointImageX.Value / 2.0, Y = measurement.Point1ImageY / 2.0 + measurement.PreviewPointImageY.Value / 2.0 }, Width = width, Height = height, RotationDegrees = 0 };
                    DrawEllipse(EllipseOverlayGeometry.Create(previewData), viewportGeometry, isDraft: true, isSelected: false);
                }

                DrawMarker(previewPoint, isSelected: false, measurement.AngleMode);
                return true;
            }

            if (measurement.MeasurementType == MeasurementType.Rectangle)
            {
                if (!measurement.PreviewPointImageX.HasValue || !measurement.PreviewPointImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.PreviewPointImageX.Value, measurement.PreviewPointImageY.Value, out Point previewPoint)) return true;
                if (measurement.TryGetPreviewRectangleData(out RectangleMeasurementData? previewData) && TryCreateViewportGeometry(out ViewportImageGeometry viewportGeometry)) DrawRectangle(RectangleOverlayGeometry.Create(previewData!), viewportGeometry, isDraft: true, isSelected: false);
                DrawMarker(previewPoint, isSelected: false, measurement.AngleMode);
                return true;
            }

            if (measurement.MeasurementType == MeasurementType.Angle && measurement.VertexImageX.HasValue && measurement.VertexImageY.HasValue)
            {
                if (!TryConvertImagePointToHostPosition(measurement.VertexImageX.Value, measurement.VertexImageY.Value, out Point vertex)) return true;

                DrawLine(point1, vertex, isDraft: false, isSelected: false, measurement.AngleMode);
                DrawMarker(vertex, isSelected: false, measurement.AngleMode);

                if (!measurement.PreviewPointImageX.HasValue || !measurement.PreviewPointImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.PreviewPointImageX.Value, measurement.PreviewPointImageY.Value, out Point previewPoint)) return true;

                DrawLine(vertex, previewPoint, isDraft: true, isSelected: false, measurement.AngleMode);

                AngleOverlayArc? arc = DrawAngleArc(point1, vertex, previewPoint, measurement.AngleMode, isSelected: false);

                DrawMarker(previewPoint, isSelected: false, measurement.AngleMode);

                if (!string.IsNullOrWhiteSpace(measurement.PreviewLabelText))
                {
                    if (measurement.AngleMode == AngleMeasurementMode.Reflex && arc.HasValue) DrawLabel(measurement.PreviewLabelText, arc.Value.LabelPosition, GetAngleBrush(measurement.AngleMode), centerOnAnchor: true);
                    else DrawLabel(measurement.PreviewLabelText, vertex, GetAngleBrush(measurement.AngleMode));
                }

                return true;
            }

            if (!measurement.PreviewPointImageX.HasValue || !measurement.PreviewPointImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.PreviewPointImageX.Value, measurement.PreviewPointImageY.Value, out Point firstPreviewPoint)) return true;

            DrawLine(point1, firstPreviewPoint, isDraft: true, isSelected: false, measurement.AngleMode);
            DrawMarker(firstPreviewPoint, isSelected: false, measurement.AngleMode);

            if (measurement.MeasurementType == MeasurementType.Length && !string.IsNullOrWhiteSpace(measurement.PreviewLabelText)) DrawLabel(measurement.PreviewLabelText, point1, firstPreviewPoint, GetAngleBrush(AngleMeasurementMode.Inner));

            return true;
        }

        private void UnsubscribeIfDetached(ViewportMeasurementViewModel measurement)
        {
            if (_attachedMeasurementItems.Contains(measurement) || ReferenceEquals(_attachedActiveDraft, measurement)) return;
            if (_subscribedMeasurements.Remove(measurement)) measurement.PropertyChanged -= OnMeasurementPropertyChanged;
        }

        private void UpdateOverlay()
        {
            Children.Clear();
            Visibility = Visibility.Visible;
            if (Tile?.CurrentDicomFrame is null) return;

            foreach (ViewportMeasurementViewModel measurement in Tile.Measurements)
            {
                if (measurement.IsComplete) TryDrawCompletedMeasurement(measurement);
            }

            if (Tile.ActiveMeasurementDraft is not null) TryDrawDraftMeasurement(Tile.ActiveMeasurementDraft);
        }
    }
}