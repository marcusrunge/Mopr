using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System;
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

            if (_attachedActiveDraft != null)
            {
                _attachedActiveDraft.PropertyChanged -= OnMeasurementPropertyChanged;
                _attachedActiveDraft.PropertyChanged += OnMeasurementPropertyChanged;
            }
        }

        private void DetachActiveDraft()
        {
            _attachedActiveDraft?.PropertyChanged -= OnMeasurementPropertyChanged;
            _attachedActiveDraft = null;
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

            tile.Measurements.CollectionChanged -= OnMeasurementsCollectionChanged;
            tile.Measurements.CollectionChanged += OnMeasurementsCollectionChanged;

            foreach (var measurement in tile.Measurements)
            {
                measurement.PropertyChanged -= OnMeasurementPropertyChanged;
                measurement.PropertyChanged += OnMeasurementPropertyChanged;
            }
            AttachActiveDraft(tile.ActiveMeasurementDraft);
        }

        private void DetachTile(ViewportTileViewModel? tile)
        {
            if (tile == null)
            {
                return;
            }

            tile.PropertyChanged -= OnTilePropertyChanged;
            tile.Measurements.CollectionChanged -= OnMeasurementsCollectionChanged;

            foreach (var measurement in tile.Measurements)
            {
                measurement.PropertyChanged -= OnMeasurementPropertyChanged;
            }

            DetachActiveDraft();
        }

        private void DrawLabel(string text, Point startPoint, Point endPoint)
        {
            var textBlock = new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(Color.FromRgb(0xDD, 0xE5, 0xEC)),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };

            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x10, 0x16, 0x1C)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x60, 0xE1, 0xEB)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 2, 5, 2),
                Child = textBlock
            };

            DrawLabelAt(border, new Point((startPoint.X + endPoint.X) / 2.0 + 8.0, (startPoint.Y + endPoint.Y) / 2.0 - 22.0));
            Children.Add(border);
        }

        private void DrawLabel(string text, Point anchorPoint)
        {
            var textBlock = new TextBlock { Text = text, Foreground = new SolidColorBrush(Color.FromRgb(0xDD, 0xE5, 0xEC)), FontSize = 11, FontWeight = FontWeights.SemiBold };
            var border = new Border { Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x10, 0x16, 0x1C)), BorderBrush = new SolidColorBrush(Color.FromRgb(0x60, 0xE1, 0xEB)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 2, 5, 2), Child = textBlock };
            DrawLabelAt(border, new Point(anchorPoint.X + 8.0, anchorPoint.Y - 22.0));
            Children.Add(border);
        }

        private static void DrawLabelAt(Border border, Point position)
        {
            SetLeft(border, Math.Max(0, position.X));
            SetTop(border, Math.Max(0, position.Y));
        }

        private void DrawLine(Point startPoint, Point endPoint, bool isDraft, bool isSelected)
        {
            var line = new Line
            {
                X1 = startPoint.X,
                Y1 = startPoint.Y,
                X2 = endPoint.X,
                Y2 = endPoint.Y,
                Stroke = new SolidColorBrush(isSelected ? Color.FromRgb(0x9A, 0xF7, 0xFF) : Color.FromRgb(0x60, 0xE1, 0xEB)),
                StrokeThickness = isSelected ? 2.5 : 1.5,
                SnapsToDevicePixels = true
            };

            if (isDraft)
            {
                line.StrokeDashArray = [4, 3];
            }

            Children.Add(line);
        }

        private void DrawMarker(Point point, bool isSelected)
        {
            var size = isSelected ? 10.0 : 8.0;
            var halfSize = size / 2.0;

            var marker = new Ellipse
            {
                Width = size,
                Height = size,
                Stroke = new SolidColorBrush(isSelected ? Color.FromRgb(0x9A, 0xF7, 0xFF) : Color.FromRgb(0x60, 0xE1, 0xEB)),
                StrokeThickness = isSelected ? 2.0 : 1.5,
                Fill = new SolidColorBrush(Color.FromArgb(0x26, 0x00, 0xE5, 0xFF)),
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

        private void OnMeasurementPropertyChanged(object? sender, PropertyChangedEventArgs e) => UpdateOverlay();

        private void OnMeasurementsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (ViewportMeasurementViewModel measurement in e.OldItems)
                {
                    measurement.PropertyChanged -= OnMeasurementPropertyChanged;
                }
            }

            if (e.NewItems != null)
            {
                foreach (ViewportMeasurementViewModel measurement in e.NewItems)
                {
                    measurement.PropertyChanged -= OnMeasurementPropertyChanged;
                    measurement.PropertyChanged += OnMeasurementPropertyChanged;
                }
            }

            UpdateOverlay();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e) => UpdateOverlay();

        private void OnTilePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (string.Equals(e.PropertyName, nameof(ViewportTileViewModel.ActiveMeasurementDraft), StringComparison.Ordinal))
            {
                AttachActiveDraft(Tile?.ActiveMeasurementDraft);
                UpdateOverlay();
                return;
            }

            if (string.Equals(e.PropertyName, nameof(ViewportTileViewModel.SelectedMeasurement), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.CurrentImage), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.CurrentDicomFrame), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.CurrentFilePath), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.Measurements), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.ZoomFactor), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.PanOffsetX), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.PanOffsetY), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.Rotation), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.IsFlippedHorizontally), StringComparison.Ordinal) || string.Equals(e.PropertyName, nameof(ViewportTileViewModel.IsFlippedVertically), StringComparison.Ordinal))
            {
                UpdateOverlay();
            }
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
            if (!measurement.IsComplete || !measurement.Point2ImageX.HasValue || !measurement.Point2ImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.Point1ImageX, measurement.Point1ImageY, out var point1) || !TryConvertImagePointToHostPosition(measurement.Point2ImageX.Value, measurement.Point2ImageY.Value, out var point2)) return false;
            if (measurement.MeasurementType == Contracts.Enums.MeasurementType.Angle)
            {
                if (!measurement.VertexImageX.HasValue || !measurement.VertexImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.VertexImageX.Value, measurement.VertexImageY.Value, out var vertex)) return false;
                DrawLine(point1, vertex, isDraft: false, measurement.IsSelected);
                DrawLine(vertex, point2, isDraft: false, measurement.IsSelected);
                DrawMarker(point1, measurement.IsSelected);
                DrawMarker(vertex, measurement.IsSelected);
                DrawMarker(point2, measurement.IsSelected);
                if (!string.IsNullOrWhiteSpace(measurement.LabelText)) DrawLabel(measurement.LabelText, vertex);
                return true;
            }

            DrawLine(point1, point2, isDraft: false, measurement.IsSelected);
            DrawMarker(point1, measurement.IsSelected);
            DrawMarker(point2, measurement.IsSelected);
            if (!string.IsNullOrWhiteSpace(measurement.LabelText)) DrawLabel(measurement.LabelText, point1, point2);
            return true;
        }

        private bool TryDrawDraftMeasurement(ViewportMeasurementViewModel measurement)
        {
            if (!TryConvertImagePointToHostPosition(measurement.Point1ImageX, measurement.Point1ImageY, out var point1)) return false;
            DrawMarker(point1, isSelected: false);
            if (!measurement.PreviewPointImageX.HasValue || !measurement.PreviewPointImageY.HasValue || !TryConvertImagePointToHostPosition(measurement.PreviewPointImageX.Value, measurement.PreviewPointImageY.Value, out var previewPoint)) return true;

            if (measurement.MeasurementType == Contracts.Enums.MeasurementType.Angle && measurement.VertexImageX.HasValue && measurement.VertexImageY.HasValue)
            {
                if (!TryConvertImagePointToHostPosition(measurement.VertexImageX.Value, measurement.VertexImageY.Value, out var vertex)) return true;
                DrawLine(point1, vertex, isDraft: false, isSelected: false);
                DrawMarker(vertex, isSelected: false);
                DrawLine(vertex, previewPoint, isDraft: true, isSelected: false);
                DrawMarker(previewPoint, isSelected: false);
                if (!string.IsNullOrWhiteSpace(measurement.PreviewLabelText)) DrawLabel(measurement.PreviewLabelText, vertex);
                return true;
            }

            DrawLine(point1, previewPoint, isDraft: true, isSelected: false);
            DrawMarker(previewPoint, isSelected: false);
            if (!string.IsNullOrWhiteSpace(measurement.PreviewLabelText)) DrawLabel(measurement.PreviewLabelText, point1, previewPoint);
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