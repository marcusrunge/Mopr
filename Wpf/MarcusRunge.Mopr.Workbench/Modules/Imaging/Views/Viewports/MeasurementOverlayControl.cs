using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Views.Viewports
{
    public sealed class MeasurementOverlayControl : Canvas
    {
        private ViewportMeasurementViewModel? _attachedActiveDraft;
        private ObservableCollection<ViewportMeasurementViewModel>? _attachedMeasurements;
        private readonly HashSet<ViewportMeasurementViewModel> _attachedMeasurementItems = [];
        private readonly HashSet<ViewportMeasurementViewModel> _subscribedMeasurements = [];

        public static readonly DependencyProperty TileProperty = DependencyProperty.Register(nameof(Tile), typeof(ViewportTileViewModel), typeof(MeasurementOverlayControl), new PropertyMetadata(null, OnTileChanged));

        public MeasurementOverlayControl()
        {
            IsHitTestVisible = false;
            Visibility = Visibility.Visible;

            SizeChanged += OnSizeChanged;
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void AttachActiveDraft(ViewportMeasurementViewModel? draft)
        {
            if (ReferenceEquals(_attachedActiveDraft, draft))
            {
                return;
            }

            DetachActiveDraft();

            _attachedActiveDraft = draft;
            if (_attachedActiveDraft != null) SubscribeMeasurement(_attachedActiveDraft);
        }

        private void DetachActiveDraft()
        {
            if (_attachedActiveDraft is not ViewportMeasurementViewModel draft) return;
            _attachedActiveDraft = null;
            UnsubscribeIfDetached(draft);
        }

        public ViewportTileViewModel? Tile
        {
            get => (ViewportTileViewModel?)GetValue(TileProperty);
            set => SetValue(TileProperty, value);
        }

        private static void OnTileChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
        {
            if (dependencyObject is not MeasurementOverlayControl overlay)
            {
                return;
            }

            overlay.DetachTile(e.OldValue as ViewportTileViewModel);
            overlay.AttachTile(e.NewValue as ViewportTileViewModel);
            overlay.UpdateOverlay();
        }

        private void AttachTile(ViewportTileViewModel? tile)
        {
            if (tile == null)
            {
                return;
            }

            tile.PropertyChanged -= OnTilePropertyChanged;
            tile.PropertyChanged += OnTilePropertyChanged;

            AttachMeasurements(tile.Measurements);
            AttachActiveDraft(tile.ActiveMeasurementDraft);
        }

        private void AttachMeasurements(ObservableCollection<ViewportMeasurementViewModel>? measurements)
        {
            if (!ReferenceEquals(_attachedMeasurements, measurements))
            {
                _attachedMeasurements?.CollectionChanged -= OnMeasurementsCollectionChanged;
                var previousMeasurements = new List<ViewportMeasurementViewModel>(_attachedMeasurementItems);
                _attachedMeasurementItems.Clear();
                foreach (var measurement in previousMeasurements) UnsubscribeIfDetached(measurement);
                _attachedMeasurements = measurements;
                _attachedMeasurements?.CollectionChanged += OnMeasurementsCollectionChanged;
            }

            SynchronizeMeasurementSubscriptions();
        }

        private void DetachMeasurements()
        {
            _attachedMeasurements?.CollectionChanged -= OnMeasurementsCollectionChanged;
            var previousMeasurements = new List<ViewportMeasurementViewModel>(_attachedMeasurementItems);
            _attachedMeasurementItems.Clear();
            foreach (var measurement in previousMeasurements) UnsubscribeIfDetached(measurement);
            _attachedMeasurements = null;
        }

        private void DetachTile(ViewportTileViewModel? tile)
        {
            if (tile == null) return;
            tile.PropertyChanged -= OnTilePropertyChanged;
            DetachMeasurements();
            DetachActiveDraft();
        }

        private void SynchronizeMeasurementSubscriptions()
        {
            var currentMeasurements = _attachedMeasurements is null ? [] : new HashSet<ViewportMeasurementViewModel>(_attachedMeasurements);
            var removedMeasurements = new List<ViewportMeasurementViewModel>();
            foreach (var measurement in _attachedMeasurementItems)
            {
                if (!currentMeasurements.Contains(measurement)) removedMeasurements.Add(measurement);
            }

            foreach (var measurement in removedMeasurements)
            {
                _attachedMeasurementItems.Remove(measurement);
                UnsubscribeIfDetached(measurement);
            }

            foreach (var measurement in currentMeasurements)
            {
                if (_attachedMeasurementItems.Add(measurement)) SubscribeMeasurement(measurement);
            }
        }

        private void SubscribeMeasurement(ViewportMeasurementViewModel measurement)
        {
            if (_subscribedMeasurements.Add(measurement)) measurement.PropertyChanged += OnMeasurementPropertyChanged;
        }

        private void UnsubscribeIfDetached(ViewportMeasurementViewModel measurement)
        {
            if (_attachedMeasurementItems.Contains(measurement) || ReferenceEquals(_attachedActiveDraft, measurement)) return;
            if (_subscribedMeasurements.Remove(measurement)) measurement.PropertyChanged -= OnMeasurementPropertyChanged;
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

        private Brush GetAngleBrush(AngleMeasurementMode mode) => (Brush)FindResource(mode == AngleMeasurementMode.Reflex ? "MeasurementReflexAngleBrush" : "MeasurementInnerAngleBrush");

        private void DrawRectangle(RectangleOverlayGeometry rectangle, ViewportImageGeometry viewportGeometry, bool isDraft, bool isSelected)
        {
            IReadOnlyList<Point> corners = rectangle.CornersImage;
            for (int index = 0; index < corners.Count; index++)
            {
                Point start = viewportGeometry.ImagePointToHostPoint(corners[index].X, corners[index].Y);
                Point end = viewportGeometry.ImagePointToHostPoint(corners[(index + 1) % corners.Count].X, corners[(index + 1) % corners.Count].Y);
                DrawLine(start, end, isDraft, isSelected, AngleMeasurementMode.Inner);
            }
        }

        private bool TryCreateViewportGeometry(out ViewportImageGeometry geometry)
        {
            geometry = default;
            return ViewportImageGeometryCalculator.TryCreate(Tile?.CurrentDicomFrame, this, Tile?.ZoomFactor ?? ViewportImageGeometryCalculator.DefaultZoomFactor, Tile?.PanOffsetX ?? 0.0, Tile?.PanOffsetY ?? 0.0, Tile?.Rotation ?? ViewportRotation.None, Tile?.IsFlippedHorizontally ?? false, Tile?.IsFlippedVertically ?? false, out geometry) && geometry.Placement.IsValid;
        }

        private void DrawLabelAt(Border border, Point position)
        {
            border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            SetLeft(border, Math.Clamp(position.X, 0.0, Math.Max(0.0, ActualWidth - border.DesiredSize.Width)));
            SetTop(border, Math.Clamp(position.Y, 0.0, Math.Max(0.0, ActualHeight - border.DesiredSize.Height)));
        }

        private AngleOverlayArc? DrawAngleArc(Point point1, Point vertex, Point point2, AngleMeasurementMode mode, bool isSelected)
        {
            if (!AngleOverlayGeometry.TryCreate(point1, vertex, point2, mode, out var arc)) return null;
            Children.Add(new Path
            {
                Data = arc.Geometry,
                Stroke = GetAngleBrush(mode),
                StrokeThickness = isSelected ? 2.5 : 1.5,
                SnapsToDevicePixels = true
            });
            return arc;
        }

        private void DrawLine(Point startPoint, Point endPoint, bool isDraft, bool isSelected, AngleMeasurementMode mode)
        {
            var line = new Line
            {
                X1 = startPoint.X,
                Y1 = startPoint.Y,
                X2 = endPoint.X,
                Y2 = endPoint.Y,
                Stroke = GetAngleBrush(mode),
                StrokeThickness = isSelected ? 2.5 : 1.5,
                SnapsToDevicePixels = true
            };

            if (isDraft) line.StrokeDashArray = [4, 3];
            Children.Add(line);
        }

        private void DrawMarker(Point point, bool isSelected, AngleMeasurementMode mode)
        {
            var size = isSelected ? 10.0 : 8.0;
            var halfSize = size / 2.0;
            var angleBrush = (SolidColorBrush)GetAngleBrush(mode);
            var marker = new Ellipse
            {
                Width = size,
                Height = size,
                Stroke = angleBrush,
                StrokeThickness = isSelected ? 2.0 : 1.5,
                Fill = new SolidColorBrush(Color.FromArgb(0x26, angleBrush.Color.R, angleBrush.Color.G, angleBrush.Color.B)),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new TranslateTransform(-halfSize, -halfSize)
            };

            SetLeft(marker, point.X);
            SetTop(marker, point.Y);

            Children.Add(marker);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            AttachTile(Tile);
            UpdateOverlay();
        }

        private void OnMeasurementPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is null or "" or nameof(ViewportMeasurementViewModel.AngleMode) or nameof(ViewportMeasurementViewModel.IsSelected) or nameof(ViewportMeasurementViewModel.PixelSpacingX) or nameof(ViewportMeasurementViewModel.PixelSpacingY) or nameof(ViewportMeasurementViewModel.Point2ImageX) or nameof(ViewportMeasurementViewModel.Point2ImageY) or nameof(ViewportMeasurementViewModel.PreviewPointImageX) or nameof(ViewportMeasurementViewModel.PreviewPointImageY) or nameof(ViewportMeasurementViewModel.RectangleData) or nameof(ViewportMeasurementViewModel.VertexImageX) or nameof(ViewportMeasurementViewModel.VertexImageY)) UpdateOverlay();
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

            if (e.PropertyName is nameof(ViewportTileViewModel.SelectedMeasurement) or nameof(ViewportTileViewModel.CurrentImage) or nameof(ViewportTileViewModel.CurrentDicomFrame) or nameof(ViewportTileViewModel.CurrentFilePath) or nameof(ViewportTileViewModel.ZoomFactor) or nameof(ViewportTileViewModel.PanOffsetX) or nameof(ViewportTileViewModel.PanOffsetY) or nameof(ViewportTileViewModel.Rotation) or nameof(ViewportTileViewModel.IsFlippedHorizontally) or nameof(ViewportTileViewModel.IsFlippedVertically)) UpdateOverlay();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e) => DetachTile(Tile);

        private bool TryConvertImagePointToHostPosition(double imageX, double imageY, out Point position)
        {
            position = default;

            if (!ViewportImageGeometryCalculator.TryCreate(Tile?.CurrentDicomFrame, this, Tile?.ZoomFactor ?? ViewportImageGeometryCalculator.DefaultZoomFactor, Tile?.PanOffsetX ?? 0.0, Tile?.PanOffsetY ?? 0.0, Tile?.Rotation ?? ViewportRotation.None, Tile?.IsFlippedHorizontally ?? false, Tile?.IsFlippedVertically ?? false, out var geometry))
            {
                return false;
            }

            if (!geometry.ContainsImagePoint(imageX, imageY))
            {
                return false;
            }

            position = geometry.ImagePointToHostPoint(imageX, imageY);

            return true;
        }

        private bool TryDrawCompletedMeasurement(ViewportMeasurementViewModel measurement)
        {
            if (!measurement.IsComplete) return false;
            if (measurement.MeasurementType == MeasurementType.Rectangle)
            {
                if (measurement.RectangleData is not { } rectangleData || !TryCreateViewportGeometry(out var viewportGeometry)) return false;
                DrawRectangle(RectangleOverlayGeometry.Create(rectangleData), viewportGeometry, isDraft: false, measurement.IsSelected);
                return true;
            }
            if (!measurement.Point2ImageX.HasValue || !measurement.Point2ImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.Point1ImageX, measurement.Point1ImageY, out var point1) || !TryConvertImagePointToHostPosition(measurement.Point2ImageX.Value, measurement.Point2ImageY.Value, out var point2)) return false;
            if (measurement.MeasurementType == MeasurementType.Angle)
            {
                if (!measurement.VertexImageX.HasValue || !measurement.VertexImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.VertexImageX.Value, measurement.VertexImageY.Value, out var vertex)) return false;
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
            if (measurement.IsComplete || !TryConvertImagePointToHostPosition(measurement.Point1ImageX, measurement.Point1ImageY, out var point1)) return false;
            DrawMarker(point1, isSelected: false, measurement.AngleMode);

            if (measurement.MeasurementType == MeasurementType.Rectangle)
            {
                if (!measurement.PreviewPointImageX.HasValue || !measurement.PreviewPointImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.PreviewPointImageX.Value, measurement.PreviewPointImageY.Value, out var previewPoint)) return true;
                if (measurement.TryGetPreviewRectangleData(out RectangleMeasurementData? previewData) && TryCreateViewportGeometry(out var viewportGeometry)) DrawRectangle(RectangleOverlayGeometry.Create(previewData!), viewportGeometry, isDraft: true, isSelected: false);
                DrawMarker(previewPoint, isSelected: false, measurement.AngleMode);
                return true;
            }

            if (measurement.MeasurementType == MeasurementType.Angle && measurement.VertexImageX.HasValue && measurement.VertexImageY.HasValue)
            {
                if (!TryConvertImagePointToHostPosition(measurement.VertexImageX.Value, measurement.VertexImageY.Value, out var vertex)) return true;
                DrawLine(point1, vertex, isDraft: false, isSelected: false, measurement.AngleMode);
                DrawMarker(vertex, isSelected: false, measurement.AngleMode);
                if (!measurement.PreviewPointImageX.HasValue || !measurement.PreviewPointImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.PreviewPointImageX.Value, measurement.PreviewPointImageY.Value, out var previewPoint)) return true;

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

            if (!measurement.PreviewPointImageX.HasValue || !measurement.PreviewPointImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.PreviewPointImageX.Value, measurement.PreviewPointImageY.Value, out var firstPreviewPoint)) return true;
            DrawLine(point1, firstPreviewPoint, isDraft: true, isSelected: false, measurement.AngleMode);
            DrawMarker(firstPreviewPoint, isSelected: false, measurement.AngleMode);
            if (measurement.MeasurementType == MeasurementType.Length && !string.IsNullOrWhiteSpace(measurement.PreviewLabelText)) DrawLabel(measurement.PreviewLabelText, point1, firstPreviewPoint, GetAngleBrush(AngleMeasurementMode.Inner));
            return true;
        }

        private void UpdateOverlay()
        {
            Children.Clear();

            Visibility = Visibility.Visible;

            if (Tile?.CurrentDicomFrame == null)
            {
                return;
            }

            foreach (var measurement in Tile.Measurements)
            {
                if (measurement.IsComplete)
                {
                    TryDrawCompletedMeasurement(measurement);
                }
            }

            if (Tile.ActiveMeasurementDraft != null)
            {
                TryDrawDraftMeasurement(Tile.ActiveMeasurementDraft);
            }
        }
    }
}