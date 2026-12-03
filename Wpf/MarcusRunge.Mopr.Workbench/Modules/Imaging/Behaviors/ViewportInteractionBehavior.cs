using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Views.Viewports;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using Microsoft.Xaml.Behaviors;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Behaviors
{
    public sealed partial class ViewportInteractionBehavior : Behavior<ViewportTile>
    {
        private const double EllipseSelectionTolerance = 7.0;
        private const double RectangleSelectionTolerance = 7.0;
        private Cursor? _ellipseDragCursor, _rectangleDragCursor, _polygonDragCursor, _annotationDragCursor;
        private FrameworkElement? _interactionHost;
        private bool _isEllipseDragging, _isRectangleDragging, _isPolygonDragging, _isAnnotationDragging, _isFreehandDrawing, _isPanDragging, _suppressNextContextMenuOpening;
        private bool _isWindowLevelDragging;
        private Point _panDragLastPosition;
        private Point _windowLevelDragStartPosition;

        protected override void OnAttached()
        {
            base.OnAttached();

            InputManager.Current.PreProcessInput += OnPreProcessInput;
            AssociatedObject.Loaded += OnAssociatedObjectLoaded;
            AssociatedObject.Unloaded += OnAssociatedObjectUnloaded;
        }

        protected override void OnDetaching()
        {
            DetachInteractionHost();

            InputManager.Current.PreProcessInput -= OnPreProcessInput;
            AssociatedObject.Loaded -= OnAssociatedObjectLoaded;
            AssociatedObject.Unloaded -= OnAssociatedObjectUnloaded;

            base.OnDetaching();
        }

        private static bool IsControlPressed() => (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control || Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl);

        private void ApplyZoomAtPointer(ViewportTileViewModel tile, MouseWheelEventArgs e)
        {
            var targetZoomFactor = e.Delta > 0 ? tile.ZoomFactor * ViewportTransformState.DefaultZoomStep : tile.ZoomFactor / ViewportTransformState.DefaultZoomStep;
            targetZoomFactor = ViewportImageGeometryCalculator.ClampZoomFactor(targetZoomFactor);

            if (Math.Abs(targetZoomFactor - tile.ZoomFactor) < 0.0001) return;

            var host = GetInteractionHost();

            if (host == null || !ViewportImageGeometryCalculator.TryCreate(tile.CurrentDicomFrame, host, tile.ZoomFactor, tile.PanOffsetX, tile.PanOffsetY, tile.Rotation, tile.IsFlippedHorizontally, tile.IsFlippedVertically, out var geometry))
            {
                // A temporary missing layout geometry must not suppress the user's zoom input.
                tile.SetZoomAndPan(targetZoomFactor, tile.PanOffsetX, tile.PanOffsetY);
                return;
            }

            var anchorHostPoint = e.GetPosition(host);
            var targetPanOffset = ViewportImageGeometryCalculator.CalculateZoomAnchoredPanOffset(geometry, targetZoomFactor, anchorHostPoint, host.ActualWidth, host.ActualHeight);
            tile.SetZoomAndPan(targetZoomFactor, targetPanOffset.X, targetPanOffset.Y);
        }

        private void AttachInteractionHost()
        {
            DetachInteractionHost();

            _interactionHost = AssociatedObject.FindName("ViewportImageHost") as FrameworkElement;

            if (_interactionHost == null)
            {
                return;
            }

            _interactionHost.PreviewKeyDown += OnPreviewKeyDown;
            _interactionHost.ContextMenuOpening += OnContextMenuOpening;
            _interactionHost.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
            _interactionHost.PreviewMouseRightButtonDown += OnPreviewMouseRightButtonDown;
            _interactionHost.LostMouseCapture += OnLostMouseCapture;
            _interactionHost.PreviewMouseWheel += OnPreviewMouseWheel;
            _interactionHost.PreviewMouseMove += OnPreviewMouseMove;
            _interactionHost.PreviewMouseLeftButtonUp += OnPreviewMouseLeftButtonUp;
            _interactionHost.MouseEnter += OnMouseEnter;
            _interactionHost.MouseLeave += OnMouseLeave;

            AssociatedObject.Tile?.PropertyChanged += OnTilePropertyChanged;
            UpdateInteractionCursor();
        }

        private void CompleteAnnotationDrag(bool cancel)
        {
            if (!_isAnnotationDragging) return;
            _isAnnotationDragging = false;
            _annotationDragCursor = null;
            if (cancel) AssociatedObject.Tile?.CancelAnnotationEdit(); else AssociatedObject.Tile?.CompleteAnnotationEdit();
            if (_interactionHost?.IsMouseCaptured == true) _interactionHost.ReleaseMouseCapture();
            UpdateInteractionCursor();
        }

        private void CompleteEllipseDrag(bool cancel)
        {
            if (!_isEllipseDragging) return;
            _isEllipseDragging = false;
            _ellipseDragCursor = null;
            if (cancel) AssociatedObject.Tile?.CancelEllipseEdit(); else AssociatedObject.Tile?.CompleteEllipseEdit();
            if (_interactionHost?.IsMouseCaptured == true) _interactionHost.ReleaseMouseCapture();
            UpdateInteractionCursor();
        }

        private void CompletePanDrag()
        {
            if (!_isPanDragging) return;
            _isPanDragging = false;
            if (_interactionHost?.IsMouseCaptured == true) _interactionHost.ReleaseMouseCapture();
        }

        private void CompleteRectangleDrag(bool cancel)
        {
            if (!_isRectangleDragging) return;
            _isRectangleDragging = false;
            _rectangleDragCursor = null;
            if (cancel) AssociatedObject.Tile?.CancelRectangleEdit(); else AssociatedObject.Tile?.CompleteRectangleEdit();
            if (_interactionHost?.IsMouseCaptured == true) _interactionHost.ReleaseMouseCapture();
            UpdateInteractionCursor();
        }

        private void CompleteWindowLevelDrag()
        {
            _isWindowLevelDragging = false;

            if (!string.IsNullOrWhiteSpace(AssociatedObject.ViewportId) && AssociatedObject.WindowLevelDragCompletedCommand?.CanExecute(AssociatedObject.ViewportId) == true)
            {
                AssociatedObject.WindowLevelDragCompletedCommand.Execute(AssociatedObject.ViewportId);
            }
        }

        private void DetachInteractionHost()
        {
            CompleteEllipseDrag(cancel: true);
            CompleteRectangleDrag(cancel: true);
            CompletePanDrag();
            _suppressNextContextMenuOpening = false;

            if (_interactionHost == null)
            {
                return;
            }

            _interactionHost.PreviewKeyDown -= OnPreviewKeyDown;
            _interactionHost.ContextMenuOpening -= OnContextMenuOpening;
            _interactionHost.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
            _interactionHost.PreviewMouseRightButtonDown -= OnPreviewMouseRightButtonDown;
            _interactionHost.LostMouseCapture -= OnLostMouseCapture;
            _interactionHost.PreviewMouseWheel -= OnPreviewMouseWheel;
            _interactionHost.PreviewMouseMove -= OnPreviewMouseMove;
            _interactionHost.PreviewMouseLeftButtonUp -= OnPreviewMouseLeftButtonUp;
            _interactionHost.MouseEnter -= OnMouseEnter;
            _interactionHost.MouseLeave -= OnMouseLeave;

            AssociatedObject.Tile?.PropertyChanged -= OnTilePropertyChanged;
            _interactionHost.ClearValue(FrameworkElement.CursorProperty);
            _interactionHost = null;
        }

        private void ExecutePixelHover(int? pixelX, int? pixelY)
        {
            var hoverInfo = new ViewportPixelHoverInfo(AssociatedObject.ViewportId, pixelX, pixelY);

            if (AssociatedObject.PixelHoverCommand?.CanExecute(hoverInfo) == true)
            {
                AssociatedObject.PixelHoverCommand.Execute(hoverInfo);
            }
        }

        private FrameworkElement? GetInteractionHost() => _interactionHost;

        private void OnAssociatedObjectLoaded(object sender, RoutedEventArgs e) => AttachInteractionHost();

        private void OnAssociatedObjectUnloaded(object sender, RoutedEventArgs e) => DetachInteractionHost();

        private void OnContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (!_suppressNextContextMenuOpening) return;
            _suppressNextContextMenuOpening = false;
            e.Handled = true;
        }

        private void OnLostMouseCapture(object sender, MouseEventArgs e)
        {
            if (_isRectangleDragging) CompleteRectangleDrag(cancel: true);
        }

        private void OnMouseEnter(object sender, MouseEventArgs e) => UpdateInteractionCursor();

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            ExecutePixelHover(null, null);
            UpdateInteractionCursor();
        }

        private void OnPreProcessInput(object sender, PreProcessInputEventArgs e)
        {
            if (e.StagingItem.Input is KeyEventArgs keyEventArgs && (keyEventArgs.Key == Key.LeftCtrl || keyEventArgs.Key == Key.RightCtrl)) UpdateInteractionCursor();
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            ViewportTileViewModel? tile = AssociatedObject.Tile;
            if (e.Key == Key.Escape)
            {
                if (_isEllipseDragging) CompleteEllipseDrag(cancel: true);
                else if (_isRectangleDragging) CompleteRectangleDrag(cancel: true);
                else if (tile?.CancelMeasurementDraft() == true) { }
                else if (tile?.SelectedMeasurement is not null) tile.SelectMeasurement(null);
                else return;
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Enter && tile?.CompletePolygonMeasurement() == true)
            {
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Delete && tile?.DeleteSelectedMeasurement() == true)
            {
                e.Handled = true;
                return;
            }
            if (!AssociatedObject.IsInteractive || !AssociatedObject.IsActive || !ViewportSliceNavigation.TryNavigate(tile, e.Key)) return;
            e.Handled = true;
        }

        private void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var viewportTile = AssociatedObject;

            if (!viewportTile.IsInteractive)
            {
                e.Handled = true;
                return;
            }

            _interactionHost?.Focus();

            if (!string.IsNullOrWhiteSpace(viewportTile.ViewportId) && viewportTile.SelectViewportCommand?.CanExecute(viewportTile.ViewportId) == true)
            {
                viewportTile.SelectViewportCommand.Execute(viewportTile.ViewportId);
            }

            if (viewportTile.Tile?.IsPanActive == true && viewportTile.Tile.CurrentDicomFrame != null)
            {
                var host = GetInteractionHost();
                if (host == null) return;
                _panDragLastPosition = e.GetPosition(host);
                _isPanDragging = true;
                host.CaptureMouse();
                e.Handled = true;
                return;
            }

            if (!viewportTile.IsWindowLevelActive && viewportTile.Tile?.CurrentDicomFrame is { } annotationFrame && GetInteractionHost() is { } annotationHost && viewportTile.Tile.SelectedMeasurement?.MeasurementType == MeasurementType.Annotation && ViewportImageGeometryCalculator.TryCreate(annotationFrame, annotationHost, viewportTile.Tile.ZoomFactor, viewportTile.Tile.PanOffsetX, viewportTile.Tile.PanOffsetY, viewportTile.Tile.Rotation, viewportTile.Tile.IsFlippedHorizontally, viewportTile.Tile.IsFlippedVertically, out var annotationGeometry) && viewportTile.Tile.SelectAnnotationAt(e.GetPosition(annotationHost), annotationGeometry, RectangleSelectionTolerance) is not null && viewportTile.Tile.BeginAnnotationMove(e.GetPosition(annotationHost), annotationGeometry))
            {
                _isAnnotationDragging = true; _annotationDragCursor = AnnotationInteractionCursorResolver.ResolveMove(); annotationHost.Cursor = _annotationDragCursor;
                if (!annotationHost.CaptureMouse()) CompleteAnnotationDrag(cancel: true);
                e.Handled = true; return;
            }

            if (!viewportTile.IsWindowLevelActive && viewportTile.Tile?.CurrentDicomFrame is { } polygonFrame && GetInteractionHost() is { } polygonHost && viewportTile.Tile.SelectedMeasurement?.MeasurementType == MeasurementType.Polygon && ViewportImageGeometryCalculator.TryCreate(polygonFrame, polygonHost, viewportTile.Tile.ZoomFactor, viewportTile.Tile.PanOffsetX, viewportTile.Tile.PanOffsetY, viewportTile.Tile.Rotation, viewportTile.Tile.IsFlippedHorizontally, viewportTile.Tile.IsFlippedVertically, out var polygonGeometry) && viewportTile.Tile.TryGetPolygonInteractionTarget(e.GetPosition(polygonHost), polygonGeometry, RectangleSelectionTolerance, out var polygonMode, out int polygonVertex) && viewportTile.Tile.BeginPolygonEdit(polygonMode, polygonVertex, e.GetPosition(polygonHost), polygonGeometry))
            {
                _polygonDragCursor = PolygonInteractionCursorResolver.Resolve(polygonMode); _isPolygonDragging = true; polygonHost.Cursor = _polygonDragCursor; polygonHost.CaptureMouse(); e.Handled = true; return;
            }

            if (!viewportTile.IsWindowLevelActive && viewportTile.Tile?.CurrentDicomFrame is { } ellipseFrame && GetInteractionHost() is { } ellipseEditHost && viewportTile.Tile.SelectedMeasurement?.MeasurementType == MeasurementType.Ellipse && ViewportImageGeometryCalculator.TryCreate(ellipseFrame, ellipseEditHost, viewportTile.Tile.ZoomFactor, viewportTile.Tile.PanOffsetX, viewportTile.Tile.PanOffsetY, viewportTile.Tile.Rotation, viewportTile.Tile.IsFlippedHorizontally, viewportTile.Tile.IsFlippedVertically, out var ellipseEditGeometry) && viewportTile.Tile.TryGetEllipseInteractionTarget(e.GetPosition(ellipseEditHost), ellipseEditGeometry, EllipseSelectionTolerance, out var ellipseEditMode, out var ellipseResizeHandle) && viewportTile.Tile.BeginEllipseEdit(ellipseEditMode, ellipseResizeHandle, e.GetPosition(ellipseEditHost), ellipseEditGeometry))
            {
                _ellipseDragCursor = EllipseInteractionCursorResolver.Resolve(ellipseEditMode, ellipseResizeHandle);
                _isEllipseDragging = true;
                ellipseEditHost.Cursor = _ellipseDragCursor;
                if (!ellipseEditHost.CaptureMouse()) CompleteEllipseDrag(cancel: true);
                e.Handled = true;
                return;
            }

            if (!viewportTile.IsWindowLevelActive && viewportTile.Tile?.CurrentDicomFrame is { } frame && GetInteractionHost() is { } editHost && viewportTile.Tile.SelectedMeasurement?.MeasurementType == MeasurementType.Rectangle && ViewportImageGeometryCalculator.TryCreate(frame, editHost, viewportTile.Tile.ZoomFactor, viewportTile.Tile.PanOffsetX, viewportTile.Tile.PanOffsetY, viewportTile.Tile.Rotation, viewportTile.Tile.IsFlippedHorizontally, viewportTile.Tile.IsFlippedVertically, out var editGeometry) && viewportTile.Tile.TryGetRectangleInteractionTarget(e.GetPosition(editHost), editGeometry, RectangleSelectionTolerance, out var editMode, out var resizeHandle) && viewportTile.Tile.BeginRectangleEdit(editMode, resizeHandle, e.GetPosition(editHost), editGeometry))
            {
                _rectangleDragCursor = RectangleInteractionCursorResolver.Resolve(editMode, resizeHandle);
                _isRectangleDragging = true;
                editHost.Cursor = _rectangleDragCursor;
                if (!editHost.CaptureMouse()) { CompleteRectangleDrag(cancel: true); return; }
                e.Handled = true;
                return;
            }

            if (viewportTile.IsMeasureActive && viewportTile.Tile?.ActiveMeasurementType == MeasurementType.Freehand && viewportTile.Tile.CurrentDicomFrame is { } freehandFrame && GetInteractionHost() is { } freehandHost && ViewportImageGeometryCalculator.TryCreate(freehandFrame, freehandHost, viewportTile.Tile.ZoomFactor, viewportTile.Tile.PanOffsetX, viewportTile.Tile.PanOffsetY, viewportTile.Tile.Rotation, viewportTile.Tile.IsFlippedHorizontally, viewportTile.Tile.IsFlippedVertically, out var freehandGeometry))
            {
                Point imagePoint = freehandGeometry.HostPointToImagePoint(e.GetPosition(freehandHost));
                if (viewportTile.Tile.BeginFreehandMeasurement(imagePoint.X, imagePoint.Y))
                {
                    _isFreehandDrawing = true;
                    freehandHost.CaptureMouse();
                }
                e.Handled = true;
                return;
            }

            if (viewportTile.IsMeasureActive)
            {
                var pointInfo = TryCreateMeasurementPointInfo(e);

                if (pointInfo != null &&
                    viewportTile.MeasurementPointCommand?.CanExecute(pointInfo) == true)
                {
                    viewportTile.MeasurementPointCommand.Execute(pointInfo);
                    if (e.ClickCount >= 2 && viewportTile.Tile?.ActiveMeasurementDraft?.MeasurementType == MeasurementType.Polygon) viewportTile.Tile.CompletePolygonMeasurement();
                }

                e.Handled = true;
                return;
            }

            if (viewportTile.IsWindowLevelActive)
            {
                var host = GetInteractionHost();

                if (host == null)
                {
                    return;
                }

                _isWindowLevelDragging = true;
                _windowLevelDragStartPosition = e.GetPosition(host);

                if (viewportTile.WindowLevelDragStartedCommand?.CanExecute(viewportTile.ViewportId) == true)
                {
                    viewportTile.WindowLevelDragStartedCommand.Execute(viewportTile.ViewportId);
                }

                e.Handled = true;
                return;
            }

            var tile = viewportTile.Tile;
            var selectionHost = GetInteractionHost();
            if (tile?.CurrentDicomFrame != null && selectionHost != null && ViewportImageGeometryCalculator.TryCreate(tile.CurrentDicomFrame, selectionHost, tile.ZoomFactor, tile.PanOffsetX, tile.PanOffsetY, tile.Rotation, tile.IsFlippedHorizontally, tile.IsFlippedVertically, out var geometry))
            {
                Point selectionPoint = e.GetPosition(selectionHost);
                if (tile.SelectAnnotationAt(selectionPoint, geometry, RectangleSelectionTolerance) is null && tile.SelectPolygonAt(selectionPoint, geometry, RectangleSelectionTolerance) is null && tile.SelectEllipseAt(selectionPoint, geometry, EllipseSelectionTolerance) is null) tile.SelectRectangleAt(selectionPoint, geometry, RectangleSelectionTolerance);
            }
            e.Handled = true;
        }

        private void OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isFreehandDrawing)
            {
                FrameworkElement? host = GetInteractionHost();
                ViewportTileViewModel? tile = AssociatedObject.Tile;
                if (host is not null && tile?.CurrentDicomFrame is not null && ViewportImageGeometryCalculator.TryCreate(tile.CurrentDicomFrame, host, tile.ZoomFactor, tile.PanOffsetX, tile.PanOffsetY, tile.Rotation, tile.IsFlippedHorizontally, tile.IsFlippedVertically, out var geometry))
                {
                    Point imagePoint = geometry.HostPointToImagePoint(e.GetPosition(host));
                    tile.AppendFreehandMeasurementPoint(imagePoint.X, imagePoint.Y);
                }
                tile?.CompleteFreehandMeasurement();
                _isFreehandDrawing = false;
                host?.ReleaseMouseCapture();
                e.Handled = true;
                return;
            }
            if (_isFreehandDrawing)
            {
                FrameworkElement? freehandHost = GetInteractionHost();
                ViewportTileViewModel? freehandTile = AssociatedObject.Tile;
                if (freehandHost is null || freehandTile?.CurrentDicomFrame is null || e.LeftButton != MouseButtonState.Pressed)
                {
                    freehandTile?.CancelMeasurementDraft();
                    _isFreehandDrawing = false;
                    freehandHost?.ReleaseMouseCapture();
                    e.Handled = true;
                    return;
                }
                if (ViewportImageGeometryCalculator.TryCreate(freehandTile.CurrentDicomFrame, freehandHost, freehandTile.ZoomFactor, freehandTile.PanOffsetX, freehandTile.PanOffsetY, freehandTile.Rotation, freehandTile.IsFlippedHorizontally, freehandTile.IsFlippedVertically, out var freehandGeometry))
                {
                    Point imagePoint = freehandGeometry.HostPointToImagePoint(e.GetPosition(freehandHost));
                    freehandTile.AppendFreehandMeasurementPoint(imagePoint.X, imagePoint.Y);
                }
                e.Handled = true;
                return;
            }

            if (_isAnnotationDragging) { CompleteAnnotationDrag(cancel: false); e.Handled = true; return; }
            if (_isPolygonDragging)
            {
                AssociatedObject.Tile?.CompletePolygonEdit(cancel: false); _isPolygonDragging = false; GetInteractionHost()?.ReleaseMouseCapture(); e.Handled = true; return;
            }
            if (_isEllipseDragging)
            {
                CompleteEllipseDrag(cancel: false);
                e.Handled = true;
                return;
            }
            if (_isRectangleDragging)
            {
                CompleteRectangleDrag(cancel: false);
                e.Handled = true;
                return;
            }
            if (_isPanDragging)
            {
                CompletePanDrag();
                e.Handled = true;
                return;
            }

            if (!_isWindowLevelDragging) return;

            CompleteWindowLevelDrag();
            e.Handled = true;
        }

        private void OnPreviewMouseMove(object sender, MouseEventArgs e)
        {
            ReportPixelHover(e);
            if (!_isEllipseDragging && !_isRectangleDragging && !_isPanDragging && !_isWindowLevelDragging) UpdateInteractionCursor(e.GetPosition(GetInteractionHost() ?? AssociatedObject));

            if (_isFreehandDrawing)
            {
                FrameworkElement? freehandHost = GetInteractionHost();
                ViewportTileViewModel? freehandTile = AssociatedObject.Tile;
                if (freehandHost is null || freehandTile?.CurrentDicomFrame is null || e.LeftButton != MouseButtonState.Pressed)
                {
                    freehandTile?.CancelMeasurementDraft();
                    _isFreehandDrawing = false;
                    freehandHost?.ReleaseMouseCapture();
                    e.Handled = true;
                    return;
                }
                if (ViewportImageGeometryCalculator.TryCreate(freehandTile.CurrentDicomFrame, freehandHost, freehandTile.ZoomFactor, freehandTile.PanOffsetX, freehandTile.PanOffsetY, freehandTile.Rotation, freehandTile.IsFlippedHorizontally, freehandTile.IsFlippedVertically, out var freehandGeometry))
                {
                    Point imagePoint = freehandGeometry.HostPointToImagePoint(e.GetPosition(freehandHost));
                    freehandTile.AppendFreehandMeasurementPoint(imagePoint.X, imagePoint.Y);
                }
                e.Handled = true;
                return;
            }

            if (_isAnnotationDragging)
            {
                FrameworkElement? annotationMoveHost = GetInteractionHost(); ViewportTileViewModel? annotationMoveTile = AssociatedObject.Tile;
                if (annotationMoveHost == null || annotationMoveTile?.CurrentDicomFrame == null || e.LeftButton != MouseButtonState.Pressed) { CompleteAnnotationDrag(cancel: true); e.Handled = true; return; }
                if (ViewportImageGeometryCalculator.TryCreate(annotationMoveTile.CurrentDicomFrame, annotationMoveHost, annotationMoveTile.ZoomFactor, annotationMoveTile.PanOffsetX, annotationMoveTile.PanOffsetY, annotationMoveTile.Rotation, annotationMoveTile.IsFlippedHorizontally, annotationMoveTile.IsFlippedVertically, out var annotationMoveGeometry)) annotationMoveTile.UpdateAnnotationMove(e.GetPosition(annotationMoveHost), annotationMoveGeometry);
                e.Handled = true; return;
            }

            if (_isPolygonDragging)
            {
                FrameworkElement? polygonEditHost = GetInteractionHost(); ViewportTileViewModel? polygonEditTile = AssociatedObject.Tile;
                if (polygonEditHost == null || polygonEditTile?.CurrentDicomFrame == null || e.LeftButton != MouseButtonState.Pressed) { polygonEditTile?.CompletePolygonEdit(cancel: true); _isPolygonDragging = false; e.Handled = true; return; }
                if (ViewportImageGeometryCalculator.TryCreate(polygonEditTile.CurrentDicomFrame, polygonEditHost, polygonEditTile.ZoomFactor, polygonEditTile.PanOffsetX, polygonEditTile.PanOffsetY, polygonEditTile.Rotation, polygonEditTile.IsFlippedHorizontally, polygonEditTile.IsFlippedVertically, out var polygonEditGeometry)) polygonEditTile.UpdatePolygonEdit(e.GetPosition(polygonEditHost), polygonEditGeometry);
                e.Handled = true; return;
            }

            if (_isEllipseDragging)
            {
                FrameworkElement? ellipseEditHost = GetInteractionHost();
                ViewportTileViewModel? ellipseTile = AssociatedObject.Tile;
                if (ellipseEditHost == null || ellipseTile?.CurrentDicomFrame == null || e.LeftButton != MouseButtonState.Pressed) { CompleteEllipseDrag(cancel: true); e.Handled = true; return; }
                if (ViewportImageGeometryCalculator.TryCreate(ellipseTile.CurrentDicomFrame, ellipseEditHost, ellipseTile.ZoomFactor, ellipseTile.PanOffsetX, ellipseTile.PanOffsetY, ellipseTile.Rotation, ellipseTile.IsFlippedHorizontally, ellipseTile.IsFlippedVertically, out var ellipseEditGeometry)) ellipseTile.UpdateEllipseEdit(e.GetPosition(ellipseEditHost), ellipseEditGeometry);
                e.Handled = true;
                return;
            }

            if (_isRectangleDragging)
            {
                FrameworkElement? editHost = GetInteractionHost();
                var tile = AssociatedObject.Tile;
                if (editHost == null || tile?.CurrentDicomFrame == null || e.LeftButton != MouseButtonState.Pressed) { CompleteRectangleDrag(cancel: true); e.Handled = true; return; }
                if (ViewportImageGeometryCalculator.TryCreate(tile.CurrentDicomFrame, editHost, tile.ZoomFactor, tile.PanOffsetX, tile.PanOffsetY, tile.Rotation, tile.IsFlippedHorizontally, tile.IsFlippedVertically, out var editGeometry)) tile.UpdateRectangleEdit(e.GetPosition(editHost), editGeometry);
                e.Handled = true;
                return;
            }

            if (_isPanDragging)
            {
                var panHost = GetInteractionHost();
                var tile = AssociatedObject.Tile;

                if (panHost == null || tile == null || e.LeftButton != MouseButtonState.Pressed)
                {
                    CompletePanDrag();
                    e.Handled = true;
                    return;
                }

                var panCurrentPosition = e.GetPosition(panHost);
                tile.AddPan(panCurrentPosition.X - _panDragLastPosition.X, panCurrentPosition.Y - _panDragLastPosition.Y);
                _panDragLastPosition = panCurrentPosition;
                e.Handled = true;
                return;
            }

            if (AssociatedObject.IsMeasureActive)
            {
                var previewPointInfo = TryCreateMeasurementPointInfo(e);

                if (previewPointInfo != null && AssociatedObject.MeasurementPreviewCommand?.CanExecute(previewPointInfo) == true)
                {
                    AssociatedObject.MeasurementPreviewCommand.Execute(previewPointInfo);
                }
            }

            if (!_isWindowLevelDragging)
            {
                return;
            }

            var host = GetInteractionHost();

            if (host == null)
            {
                CompleteWindowLevelDrag();
                return;
            }

            if (e.LeftButton != MouseButtonState.Pressed)
            {
                CompleteWindowLevelDrag();
                e.Handled = true;
                return;
            }

            var currentPosition = e.GetPosition(host);

            var totalDeltaX = currentPosition.X - _windowLevelDragStartPosition.X;
            var totalDeltaY = currentPosition.Y - _windowLevelDragStartPosition.Y;

            var dragInfo = new ViewportWindowLevelDragInfo(AssociatedObject.ViewportId, totalDeltaX, totalDeltaY);

            if (AssociatedObject.WindowLevelDragCommand?.CanExecute(dragInfo) == true)
            {
                AssociatedObject.WindowLevelDragCommand.Execute(dragInfo);
            }

            e.Handled = true;
        }

        private void OnPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (AssociatedObject.Tile?.CancelMeasurementDraft() != true) return;
            _suppressNextContextMenuOpening = true;
            e.Handled = true;
        }

        private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var viewportTile = AssociatedObject;
            var tile = viewportTile.Tile;

            if (!viewportTile.IsInteractive || tile?.CurrentDicomFrame == null) return;

            SelectAndFocusViewport();

            var shouldZoom = IsControlPressed() && tile.IsZoomActive;

            if (shouldZoom)
            {
                ApplyZoomAtPointer(tile, e);
                e.Handled = true;
                return;
            }

            var sliceDelta = ViewportSliceNavigation.GetWheelSliceDelta(e.Delta);

            if (sliceDelta == 0) return;

            tile.RequestSliceNavigation(sliceDelta);
            e.Handled = true;
        }

        private void OnTilePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_isEllipseDragging && e.PropertyName is nameof(ViewportTileViewModel.CurrentSlice) or nameof(ViewportTileViewModel.CurrentDicomFrame) or nameof(ViewportTileViewModel.ActiveTool)) CompleteEllipseDrag(cancel: true);
            if (_isRectangleDragging && e.PropertyName is nameof(ViewportTileViewModel.CurrentSlice) or nameof(ViewportTileViewModel.CurrentDicomFrame) or nameof(ViewportTileViewModel.ActiveTool)) CompleteRectangleDrag(cancel: true);

            if (!_isRectangleDragging
                && e.PropertyName is (null or ""
                    or nameof(ViewportTileViewModel.ActiveTool)
                    or nameof(ViewportTileViewModel.CurrentDicomFrame)
                    or nameof(ViewportTileViewModel.CurrentSlice)
                    or nameof(ViewportTileViewModel.SelectedMeasurement)
                    or nameof(ViewportTileViewModel.ZoomFactor)
                    or nameof(ViewportTileViewModel.PanOffsetX)
                    or nameof(ViewportTileViewModel.PanOffsetY)
                    or nameof(ViewportTileViewModel.Rotation)
                    or nameof(ViewportTileViewModel.IsFlippedHorizontally)
                    or nameof(ViewportTileViewModel.IsFlippedVertically))) UpdateInteractionCursor();
        }

        private void ReportPixelHover(MouseEventArgs e)
        {
            var hoverInfo = TryCreatePixelHoverInfo(e);

            if (hoverInfo == null)
            {
                ExecutePixelHover(null, null);

                return;
            }

            ExecutePixelHover(hoverInfo.PixelX, hoverInfo.PixelY);
        }

        private void SelectAndFocusViewport()
        {
            if (!string.IsNullOrWhiteSpace(AssociatedObject.ViewportId) && AssociatedObject.SelectViewportCommand?.CanExecute(AssociatedObject.ViewportId) == true) AssociatedObject.SelectViewportCommand.Execute(AssociatedObject.ViewportId);
            _interactionHost?.Focus();
        }

        private ViewportMeasurementPointInfo? TryCreateMeasurementPointInfo(MouseEventArgs e)
        {
            var host = GetInteractionHost();

            if (host == null)
            {
                return null;
            }

            var tile = AssociatedObject.Tile;
            if (!ViewportImageGeometryCalculator.TryCreate(tile?.CurrentDicomFrame, host, tile?.ZoomFactor ?? ViewportImageGeometryCalculator.DefaultZoomFactor, tile?.PanOffsetX ?? 0.0, tile?.PanOffsetY ?? 0.0, tile?.Rotation ?? ViewportRotation.None, tile?.IsFlippedHorizontally ?? false, tile?.IsFlippedVertically ?? false, out var geometry))
            {
                return null;
            }

            var hostPoint = e.GetPosition(host);

            if (!geometry.ContainsHostPoint(hostPoint))
            {
                return null;
            }

            var imagePoint = geometry.HostPointToImagePoint(hostPoint);

            if (!geometry.ContainsImagePoint(imagePoint.X, imagePoint.Y))
            {
                return null;
            }

            return new ViewportMeasurementPointInfo(AssociatedObject.ViewportId, imagePoint.X, imagePoint.Y);
        }

        private ViewportPixelHoverInfo? TryCreatePixelHoverInfo(MouseEventArgs e)
        {
            var host = GetInteractionHost();

            if (host == null)
            {
                return null;
            }

            var tile = AssociatedObject.Tile;
            if (!ViewportImageGeometryCalculator.TryCreate(tile?.CurrentDicomFrame, host, tile?.ZoomFactor ?? ViewportImageGeometryCalculator.DefaultZoomFactor, tile?.PanOffsetX ?? 0.0, tile?.PanOffsetY ?? 0.0, tile?.Rotation ?? ViewportRotation.None, tile?.IsFlippedHorizontally ?? false, tile?.IsFlippedVertically ?? false, out var geometry))
            {
                return null;
            }

            var hostPoint = e.GetPosition(host);

            if (!geometry.ContainsHostPoint(hostPoint))
            {
                return null;
            }

            var imagePoint = geometry.HostPointToImagePoint(hostPoint);

            if (!geometry.ContainsImagePoint(imagePoint.X, imagePoint.Y))
            {
                return null;
            }

            var pixelX = geometry.ToPixelX(imagePoint.X);
            var pixelY = geometry.ToPixelY(imagePoint.Y);

            if (pixelX < 0 || pixelY < 0 || pixelX >= geometry.FrameWidth || pixelY >= geometry.FrameHeight)
            {
                return null;
            }

            return new ViewportPixelHoverInfo(AssociatedObject.ViewportId, pixelX, pixelY);
        }

        private bool TryResolveRoiCursor(Point hostPoint, out Cursor cursor)
        {
            cursor = Cursors.Arrow;

            FrameworkElement? host = _interactionHost;
            ViewportTileViewModel? tile = AssociatedObject.Tile;
            DicomImageFrame? frame = tile?.CurrentDicomFrame;

            if (host is null || tile is null || frame is null || AssociatedObject.IsWindowLevelActive) return false;
            if (!ViewportImageGeometryCalculator.TryCreate(frame, host, tile.ZoomFactor, tile.PanOffsetX, tile.PanOffsetY, tile.Rotation, tile.IsFlippedHorizontally, tile.IsFlippedVertically, out ViewportImageGeometry geometry)) return false;

            if (tile.TryGetPolygonInteractionTarget(hostPoint, geometry, RectangleSelectionTolerance, out PolygonInteractionMode polygonMode, out _))
            {
                cursor = PolygonInteractionCursorResolver.Resolve(polygonMode);
                return true;
            }

            if (tile.TryGetEllipseInteractionTarget(hostPoint, geometry, EllipseSelectionTolerance, out EllipseInteractionMode ellipseMode, out EllipseResizeHandle ellipseResizeHandle))
            {
                cursor = EllipseInteractionCursorResolver.Resolve(ellipseMode, ellipseResizeHandle);
                return true;
            }

            if (!tile.TryGetRectangleInteractionTarget(hostPoint, geometry, RectangleSelectionTolerance, out RectangleInteractionMode rectangleMode, out RectangleResizeHandle rectangleResizeHandle)) return false;

            cursor = RectangleInteractionCursorResolver.Resolve(rectangleMode, rectangleResizeHandle);
            return true;
        }

        private void UpdateInteractionCursor() => UpdateInteractionCursor(_interactionHost == null ? default : Mouse.GetPosition(_interactionHost));

        private void UpdateInteractionCursor(Point hostPoint)
        {
            if (_interactionHost is null) return;
            if (_isPolygonDragging && _polygonDragCursor is not null) { _interactionHost.Cursor = _polygonDragCursor; return; }
            if (_isEllipseDragging && _ellipseDragCursor is not null) { _interactionHost.Cursor = _ellipseDragCursor; return; }
            if (_isRectangleDragging && _rectangleDragCursor is not null) { _interactionHost.Cursor = _rectangleDragCursor; return; }
            if (!_interactionHost.IsMouseOver) { _interactionHost.ClearValue(FrameworkElement.CursorProperty); return; }
            if (TryResolveRoiCursor(hostPoint, out Cursor roiCursor)) { _interactionHost.Cursor = roiCursor; return; }

            ViewportTileViewModel? tile = AssociatedObject.Tile;

            if (tile?.IsZoomActive == true && IsControlPressed()) { _interactionHost.Cursor = Cursors.ScrollNS; return; }
            if (tile?.IsPanActive == true) { _interactionHost.Cursor = Cursors.SizeAll; return; }
            if (AssociatedObject.IsMeasureActive) { _interactionHost.Cursor = Cursors.Cross; return; }
            if (AssociatedObject.IsWindowLevelActive) { _interactionHost.Cursor = Cursors.ScrollAll; return; }

            _interactionHost.ClearValue(FrameworkElement.CursorProperty);
        }
    }
}