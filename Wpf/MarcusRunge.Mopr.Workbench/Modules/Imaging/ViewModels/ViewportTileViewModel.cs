using System.Globalization;
using System.Collections.Specialized;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Events;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Models;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed partial class ViewportTileViewModel : BindableBase
    {
        private readonly IImagingMeasurementInstanceResolver _measurementInstanceResolver;

        private readonly IImagingMeasurementSessionStore _measurementSessionStore;

        private readonly ViewportMeasurementState _measurementState = new();
        private readonly string _title;

        private readonly ViewportTransformState _transformState = new();

        private readonly string _viewportId;

        private EllipseResizeHandle _activeEllipseResizeHandle;
        private ViewportMeasurementViewModel? _activeMeasurementDraft, _selectedMeasurement, _ellipseEditMeasurement, _rectangleEditMeasurement, _polygonEditMeasurement, _annotationEditMeasurement;
        private MeasurementType _activeMeasurementType = MeasurementType.Length;
        private int _activePolygonVertexIndex = -1;
        private RectangleResizeHandle _activeRectangleResizeHandle;
        private ImagingTool _activeTool;
        private DicomImageFrame? _currentDicomFrame;
        private string? _currentFileName, _currentFilePath;
        private ImageSource? _currentImage;
        private int? _currentPixelX, _currentPixelY;
        private int _currentSlice = 1, _sliceCount = 1;
        private EllipseOverlayGeometry? _ellipseEditGeometry;
        private Point _ellipseEditStartImage, _ellipseRotateStartVector, _annotationEditStartImage, _annotationEditStartLocation;
        private EllipseInteractionMode _ellipseInteractionMode;
        private IReadOnlyList<DicomImagePosition> _imagePositions = [];
        private ImagingMeasurementInstanceKey? _measurementInstanceKey;
        private ObservableCollection<ViewportMeasurementViewModel> _measurements = [];
        private CultureInfo _displayCulture = CultureInfo.CurrentUICulture;
        private PolygonOverlayGeometry? _polygonEditGeometry;
        private PolygonInteractionMode _polygonInteractionMode;
        private RectangleOverlayGeometry? _rectangleEditGeometry;
        private Point _rectangleEditStartImage, _rectangleRotateStartVector, _polygonEditStartImage;
        private RectangleInteractionMode _rectangleInteractionMode;
        private SeriesInfo? _series;

        private IReadOnlyList<string> _seriesFiles = [];

        private double? _windowCenter, _windowWidth, _currentPixelValue;

        public ViewportTileViewModel(string viewportId, string title, IImagingMeasurementSessionStore measurementSessionStore, IImagingMeasurementInstanceResolver measurementInstanceResolver)
        {
            if (string.IsNullOrWhiteSpace(viewportId)) throw new ArgumentException("The viewport ID must not be empty.", nameof(viewportId));
            _viewportId = viewportId;
            _title = title ?? throw new ArgumentNullException(nameof(title));
            _measurementSessionStore = measurementSessionStore ?? throw new ArgumentNullException(nameof(measurementSessionStore));
            _measurementInstanceResolver = measurementInstanceResolver ?? throw new ArgumentNullException(nameof(measurementInstanceResolver));
            _transformState.PropertyChanged += OnTransformStatePropertyChanged;
            _measurements.CollectionChanged += OnMeasurementsCollectionChanged;
        }

        internal void ApplyDisplayCulture(CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(culture);
            _displayCulture = culture;
            foreach (var measurement in _measurements) measurement.ApplyDisplayCulture(culture);
            _activeMeasurementDraft?.ApplyDisplayCulture(culture);
            RaisePropertyChanged(nameof(MeasurementDisplayText));
        }

        private void OnMeasurementsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems is null) return;
            foreach (ViewportMeasurementViewModel measurement in e.NewItems) measurement.ApplyDisplayCulture(_displayCulture);
        }

        public event EventHandler<ViewportSliceNavigationRequestedEventArgs>? SliceNavigationRequested;

        public event EventHandler<ViewportStateChangedEventArgs>? ViewportStateChanged;

        public ViewportMeasurementViewModel? ActiveMeasurementDraft
        {
            get => _activeMeasurementDraft;
            private set
            {
                if (SetProperty(ref _activeMeasurementDraft, value))
                {
                    value?.ApplyDisplayCulture(_displayCulture);
                    RaisePropertyChanged(nameof(MeasurementDisplayText));
                }
            }
        }

        public MeasurementType ActiveMeasurementType => _activeMeasurementType;

        public ImagingTool ActiveTool
        {
            get => _activeTool;
            private set
            {
                if (SetProperty(ref _activeTool, value))
                {
                    ResetMeasurementDraft();
                    RaisePropertyChanged(nameof(IsPanActive));
                    RaisePropertyChanged(nameof(IsZoomActive));
                }
            }
        }

        public bool CanZoomIn => _transformState.CanZoomIn;
        public bool CanZoomOut => _transformState.CanZoomOut;

        public DicomImageFrame? CurrentDicomFrame
        {
            get => _currentDicomFrame;
            set
            {
                if (ReferenceEquals(_currentDicomFrame, value)) return;
                CancelEllipseEdit();
                CancelRectangleEdit();
                if (!SetProperty(ref _currentDicomFrame, value)) return;
                foreach (var measurement in Measurements)
                {
                    measurement.SetDicomFrameContext(value);
                    measurement.RefreshEllipseStatistics(value);
                    measurement.RefreshRectangleStatistics(value);
                }
                ActiveMeasurementDraft?.SetDicomFrameContext(value);
                RaiseMeasurementPropertiesChanged();
            }
        }

        public string CurrentFileDisplayText => string.IsNullOrWhiteSpace(CurrentFileName) ? $"{Resources.ViewportTile_File}: -" : $"{Resources.ViewportTile_File}: {CurrentFileName}";

        public string? CurrentFileName
        {
            get => _currentFileName;
            private set
            {
                if (SetProperty(ref _currentFileName, value))
                {
                    RaisePropertyChanged(nameof(CurrentFileDisplayText));
                    RaisePropertyChanged(nameof(CurrentFileToolTipText));
                }
            }
        }

        public string? CurrentFilePath
        {
            get => _currentFilePath;
            private set
            {
                if (SetProperty(ref _currentFilePath, value))
                {
                    RaisePropertyChanged(nameof(CurrentFileToolTipText));
                }
            }
        }

        public string CurrentFileToolTipText => string.IsNullOrWhiteSpace(CurrentFilePath) ? Resources.ViewportTile_NoFile : $"{Resources.ViewportTile_ActualFile}:{Environment.NewLine}{CurrentFilePath}";

        public ImageSource? CurrentImage
        {
            get => _currentImage;
            set
            {
                if (SetProperty(ref _currentImage, value))
                {
                    RaisePropertyChanged(nameof(IsEmptyViewerVisible));
                }
            }
        }

        public DicomImagePosition? CurrentImagePosition => CurrentSlice > 0 && CurrentSlice <= ImagePositions.Count ? ImagePositions[CurrentSlice - 1] : null;

        public string CurrentPixelDisplayText
        {
            get
            {
                if (!CurrentPixelX.HasValue || !CurrentPixelY.HasValue || !CurrentPixelValue.HasValue)
                {
                    return $"{Resources.ViewportTile_Pixel}: -";
                }

                if (string.Equals(CurrentDicomFrame?.Modality, "CT", StringComparison.OrdinalIgnoreCase))
                {
                    return string.Format(Resources.Status_PixelCtFormat, CurrentPixelX.Value, CurrentPixelY.Value, CurrentPixelValue.Value);
                }

                return string.Format(Resources.Status_PixelValueFormat, CurrentPixelX.Value, CurrentPixelY.Value, CurrentPixelValue.Value);
            }
        }

        public double? CurrentPixelValue
        {
            get => _currentPixelValue;
            private set
            {
                if (SetProperty(ref _currentPixelValue, value))
                {
                    RaisePropertyChanged(nameof(CurrentPixelDisplayText));
                }
            }
        }

        public int? CurrentPixelX
        {
            get => _currentPixelX;
            private set
            {
                if (SetProperty(ref _currentPixelX, value))
                {
                    RaisePropertyChanged(nameof(CurrentPixelDisplayText));
                }
            }
        }

        public int? CurrentPixelY
        {
            get => _currentPixelY;
            private set
            {
                if (SetProperty(ref _currentPixelY, value))
                {
                    RaisePropertyChanged(nameof(CurrentPixelDisplayText));
                }
            }
        }

        public int CurrentSlice
        {
            get => _currentSlice;
            private set
            {
                if (SetProperty(ref _currentSlice, value))
                {
                    RaisePropertyChanged(nameof(CurrentImagePosition));
                    RaisePropertyChanged(nameof(SliceDisplayText));
                }
            }
        }

        public string DisplaySubtitle => Series == null ? Resources.ViewportTile_Series_None : $"{Series.Modality} · {SliceCount} {Resources.ViewportTile_Images}";
        public string DisplayTitle => Series == null ? Title : Series.Name;
        public IReadOnlyList<DicomImagePosition> ImagePositions { get => _imagePositions; private set => SetProperty(ref _imagePositions, value); }
        public bool IsEllipseEditing => _ellipseEditMeasurement is not null;
        public bool IsEmptyViewerVisible => CurrentImage == null;
        public bool IsFlippedHorizontally => _transformState.IsFlippedHorizontally;
        public bool IsFlippedVertically => _transformState.IsFlippedVertically;
        public bool IsPanActive => ActiveTool == ImagingTool.Pan;
        public bool IsRectangleEditing => _rectangleEditMeasurement is not null;
        public bool IsZoomActive => ActiveTool == ImagingTool.Zoom;

        public string MeasurementDisplayText
        {
            get
            {
                if (ActiveMeasurementDraft?.PreviewAngleDegrees.HasValue == true)
                {
                    return string.Format(Resources.Status_MeasurementAngleFormat, ActiveMeasurementDraft.PreviewAngleDegrees.Value);
                }

                if (ActiveMeasurementDraft?.PreviewDistanceMillimeters.HasValue == true)
                {
                    return string.Format(Resources.Status_MeasurementMillimeterFormat, ActiveMeasurementDraft.PreviewDistanceMillimeters.Value);
                }

                if (ActiveMeasurementDraft?.PreviewDistancePixels.HasValue == true)
                {
                    return string.Format(Resources.Status_MeasurementPixelFormat, ActiveMeasurementDraft.PreviewDistancePixels.Value);
                }

                var lastMeasurement = Measurements.Count > 0 ? Measurements[^1] : null;

                if (lastMeasurement == null)
                {
                    return Resources.Status_MeasurementEmpty;
                }

                if (lastMeasurement.AngleDegrees.HasValue)
                {
                    return string.Format(Resources.Status_MeasurementAngleFormat, lastMeasurement.AngleDegrees.Value);
                }

                if (lastMeasurement.DistanceMillimeters.HasValue)
                {
                    return string.Format(Resources.Status_MeasurementMillimeterFormat, lastMeasurement.DistanceMillimeters.Value);
                }

                if (lastMeasurement.DistancePixels.HasValue)
                {
                    return string.Format(Resources.Status_MeasurementPixelFormat, lastMeasurement.DistancePixels.Value);
                }

                return Resources.Status_MeasurementEmpty;
            }
        }

        internal ImagingMeasurementInstanceKey? ActiveMeasurementInstanceKey => _measurementInstanceKey;

        public ObservableCollection<ViewportMeasurementViewModel> Measurements
        {
            get => _measurements;
            private set
            {
                if (ReferenceEquals(_measurements, value)) return;
                _measurements.CollectionChanged -= OnMeasurementsCollectionChanged;
                _measurements = value;
                _measurements.CollectionChanged += OnMeasurementsCollectionChanged;
                ApplyDisplayCulture(_displayCulture);
                RaisePropertyChanged();
                RaiseMeasurementPropertiesChanged();
            }
        }

        public double PanOffsetX => _transformState.PanOffsetX;
        public double PanOffsetY => _transformState.PanOffsetY;
        public ViewportRotation Rotation => _transformState.Rotation;

        public ViewportMeasurementViewModel? SelectedMeasurement
        {
            get => _selectedMeasurement;
            private set
            {
                if (ReferenceEquals(_selectedMeasurement, value))
                {
                    return;
                }

                _selectedMeasurement?.IsSelected = false;

                _selectedMeasurement = value;

                _selectedMeasurement?.IsSelected = true;

                RaisePropertyChanged(nameof(SelectedMeasurement));
            }
        }

        public SeriesInfo? Series
        {
            get => _series;
            private set
            {
                if (SetProperty(ref _series, value))
                {
                    RaisePropertyChanged(nameof(DisplayTitle));
                    RaisePropertyChanged(nameof(DisplaySubtitle));
                }
            }
        }

        public IReadOnlyList<string> SeriesFiles { get => _seriesFiles; private set => SetProperty(ref _seriesFiles, value); }

        public int SliceCount
        {
            get => _sliceCount;
            private set
            {
                if (SetProperty(ref _sliceCount, value))
                {
                    RaisePropertyChanged(nameof(DisplaySubtitle));
                    RaisePropertyChanged(nameof(SliceDisplayText));
                }
            }
        }

        public string SliceDisplayText => $"{CurrentSlice}/{SliceCount}";
        public string Title => _title;
        public string ViewportId => _viewportId;
        public double? WindowCenter => _windowCenter;
        public string WindowDisplayText => !WindowCenter.HasValue || !WindowWidth.HasValue ? $"{Resources.ViewportTile_WindowLevel}: {Resources.ViewportTile_Default}" : $"{Resources.ViewportTile_WindowLevel}: {WindowWidth.Value:0}/{WindowCenter.Value:0}";
        public double? WindowWidth => _windowWidth;
        public double ZoomFactor => _transformState.ZoomFactor;

        public void AddPan(double horizontalDelta, double verticalDelta)
        {
            if (_transformState.AddPan(horizontalDelta, verticalDelta)) PublishLocal(new ViewportPanChange(ViewportId, PanOffsetX, PanOffsetY, ViewportStateChangeOrigin.Local));
        }

        public void ApplySynchronizedStateChange(ViewportStateChange change)
        {
            ArgumentNullException.ThrowIfNull(change);
            if (change.Origin != ViewportStateChangeOrigin.Synchronization) throw new ArgumentException("Only synchronization-origin changes may be applied to a target viewport.", nameof(change));
            if (string.Equals(change.SourceViewportId, ViewportId, StringComparison.Ordinal)) throw new ArgumentException("A viewport cannot apply its own synchronized state change.", nameof(change));
            switch (change)
            {
                case ViewportSliceChange value: SetSliceCore(value.CurrentSlice); break;
                case ViewportWindowLevelChange value: ApplyWindowLevel(value.WindowCenter, value.WindowWidth, false); break;
                case ViewportZoomChange value: _transformState.SetZoom(value.ZoomFactor); break;
                case ViewportPanChange value: _transformState.SetPan(value.PanOffsetX, value.PanOffsetY); break;
                case ViewportRotationChange value: _transformState.SetRotation(value.Rotation); break;
                case ViewportHorizontalFlipChange value: _transformState.SetHorizontalFlip(value.IsFlippedHorizontally); break;
                case ViewportVerticalFlipChange value: _transformState.SetVerticalFlip(value.IsFlippedVertically); break;
                default: throw new ArgumentOutOfRangeException(nameof(change), change, "The viewport state change type is not supported.");
            }
        }

        public void BeginOrCompleteMeasurement(double imageX, double imageY)
        {
            if (_activeMeasurementType == MeasurementType.Ellipse && _measurementState.PointCount == 1 && !ViewportMeasurementViewModel.CanCreateEllipse(new Point2D { X = _measurementState.Point1X!.Value, Y = _measurementState.Point1Y!.Value }, new Point2D { X = imageX, Y = imageY })) return;
            if (_activeMeasurementType == MeasurementType.Rectangle && _measurementState.PointCount == 1 && !ViewportMeasurementViewModel.CanCreateRectangle(new Point2D { X = _measurementState.Point1X!.Value, Y = _measurementState.Point1Y!.Value }, new Point2D { X = imageX, Y = imageY })) return;
            if (!_measurementState.TrySetNextPoint(imageX, imageY)) return;
            if (_measurementState.PointCount == 1)
            {
                Point2D point = new() { X = imageX, Y = imageY };
                ActiveMeasurementDraft = _activeMeasurementType switch
                {
                    MeasurementType.Angle => ViewportMeasurementViewModel.CreateNewAngle(point),
                    MeasurementType.Ellipse => ViewportMeasurementViewModel.CreateNewEllipseDraft(point),
                    MeasurementType.Rectangle => ViewportMeasurementViewModel.CreateNewRectangleDraft(point),
                    MeasurementType.Polygon => ViewportMeasurementViewModel.CreateNewPolygonDraft(point),
                    _ => ViewportMeasurementViewModel.CreateNewLength(point)
                };
                ActiveMeasurementDraft.SetDicomFrameContext(CurrentDicomFrame);
                ActiveMeasurementDraft.SetDicomFrameContext(CurrentDicomFrame);
                RaiseMeasurementPropertiesChanged();
                return;
            }

            ViewportMeasurementViewModel draft = ActiveMeasurementDraft ?? throw new InvalidOperationException("A measurement draft must exist after its first point.");
            _measurementState.ClearPreviewPoint();
            if (_activeMeasurementType == MeasurementType.Polygon)
            {
                draft.AddPolygonPoint(new Point2D { X = imageX, Y = imageY });
                draft.SetDicomFrameContext(CurrentDicomFrame);
                RaiseMeasurementPropertiesChanged();
                return;
            }
            if (_activeMeasurementType == MeasurementType.Angle && _measurementState.PointCount == 2)
            {
                draft.SetVertex(new Point2D { X = imageX, Y = imageY });
                draft.SetDicomFrameContext(CurrentDicomFrame);
                RaiseMeasurementPropertiesChanged();
                return;
            }

            if (!_measurementState.IsComplete) return;
            draft.SetDicomFrameContext(CurrentDicomFrame);
            draft.Complete(imageX, imageY);
            ImagingMeasurementInstanceKey instanceKey = _measurementInstanceKey ?? throw new InvalidOperationException("The displayed DICOM instance is not resolved for measurement creation.");
            _measurementSessionStore.Create(instanceKey, draft);
            draft.RefreshEllipseStatistics(CurrentDicomFrame);
            draft.RefreshRectangleStatistics(CurrentDicomFrame);
            _measurementState.Clear();
            ActiveMeasurementDraft = null;
            SelectedMeasurement = draft;
            RaiseMeasurementPropertiesChanged();
        }

        public ViewportMeasurementViewModel CreateAnnotation(double imageX, double imageY, string text)
        {
            if (_activeMeasurementType != MeasurementType.Annotation) throw new InvalidOperationException("Annotation creation requires the active annotation measurement type.");
            if (CurrentDicomFrame is null) throw new InvalidOperationException("An annotation cannot be created without a displayed DICOM frame.");
            if (imageX < 0 || imageY < 0 || imageX >= CurrentDicomFrame.Width || imageY >= CurrentDicomFrame.Height) throw new ArgumentOutOfRangeException(nameof(imageX), "The annotation location must be inside the displayed image.");
            ImagingMeasurementInstanceKey instanceKey = _measurementInstanceKey ?? throw new InvalidOperationException("The displayed DICOM instance is not resolved for annotation creation.");
            ViewportMeasurementViewModel annotation = ViewportMeasurementViewModel.CreateNewAnnotation(new Point2D { X = imageX, Y = imageY }, text);
            annotation.SetDicomFrameContext(CurrentDicomFrame);
            _measurementSessionStore.Create(instanceKey, annotation);
            SelectedMeasurement = annotation;
            RaiseMeasurementPropertiesChanged();
            return annotation;
        }

        public bool CancelMeasurementDraft()
        {
            if (ActiveMeasurementDraft is null) return false;
            ResetMeasurementDraft();
            RaiseMeasurementPropertiesChanged();
            return true;
        }

        public void ClearCurrentPixel()
        {
            CurrentPixelX = null;
            CurrentPixelY = null;
            CurrentPixelValue = null;
        }

        public void ClearMeasurements()
        {
            CancelEllipseEdit();
            CancelRectangleEdit();
            SelectedMeasurement = null;
            ResetMeasurementDraft();
            _measurementInstanceKey = null;
            Measurements = [];
            RaiseMeasurementPropertiesChanged();
        }

        public bool CompletePolygonMeasurement()
        {
            if (_activeMeasurementType != MeasurementType.Polygon || ActiveMeasurementDraft is not { } draft || !_measurementState.CanCompletePolygon || !draft.CompletePolygon())
            {
                return false;
            }

            // Polygon statistics can only be calculated after CompletePolygon has
            // created and validated the canonical PolygonMeasurementData.
            draft.SetDicomFrameContext(CurrentDicomFrame);

            ImagingMeasurementInstanceKey instanceKey = _measurementInstanceKey ?? throw new InvalidOperationException("The displayed DICOM instance is not resolved for measurement creation.");

            _measurementSessionStore.Create(instanceKey, draft);

            ObservableCollection<ViewportMeasurementViewModel> registeredMeasurements = _measurementSessionStore.GetMeasurements(instanceKey);
            if (!ReferenceEquals(Measurements, registeredMeasurements)) Measurements = registeredMeasurements;
            if (!Measurements.Contains(draft)) throw new InvalidOperationException($"Completed polygon measurement '{draft.Id}' was not registered in the active instance collection.");

            _measurementState.Clear();
            ActiveMeasurementDraft = null;
            SelectedMeasurement = draft;

            RaiseMeasurementPropertiesChanged();

            return true;
        }

        public void DeleteMeasurements(IEnumerable<ViewportMeasurementViewModel> measurements)
        {
            if (measurements == null)
            {
                return;
            }

            var measurementsToRemove = new List<ViewportMeasurementViewModel>();

            foreach (var measurement in measurements)
            {
                if (measurement != null && Measurements.Contains(measurement) && !measurementsToRemove.Contains(measurement))
                {
                    measurementsToRemove.Add(measurement);
                }
            }

            if (measurementsToRemove.Count == 0)
            {
                return;
            }

            if (SelectedMeasurement != null && measurementsToRemove.Contains(SelectedMeasurement))
            {
                SelectedMeasurement = null;
            }

            ImagingMeasurementInstanceKey instanceKey = _measurementInstanceKey ?? throw new InvalidOperationException("The displayed DICOM instance is not resolved for measurement deletion.");
            foreach (var measurement in measurementsToRemove) _measurementSessionStore.Delete(instanceKey, measurement);

            RaiseMeasurementPropertiesChanged();
        }

        public bool DeleteSelectedMeasurement()
        {
            if (SelectedMeasurement is not { } measurement) return false;
            DeleteMeasurements([measurement]);
            return true;
        }

        public void FitToView() => ResetViewTransform();

        public void FlipHorizontal()
        {
            if (_transformState.FlipHorizontal()) PublishLocal(new ViewportHorizontalFlipChange(ViewportId, IsFlippedHorizontally, ViewportStateChangeOrigin.Local));
        }

        public void FlipVertical()
        {
            if (_transformState.FlipVertical()) PublishLocal(new ViewportVerticalFlipChange(ViewportId, IsFlippedVertically, ViewportStateChangeOrigin.Local));
        }

        public void MoveSlice(int delta) => SetSlice(CurrentSlice + delta);

        public void RequestSliceNavigation(int delta)
        {
            if (delta == 0 || SeriesFiles.Count == 0) return;
            SliceNavigationRequested?.Invoke(this, new ViewportSliceNavigationRequestedEventArgs(delta));
        }

        public void ResetFlip()
        {
            if (_transformState.SetHorizontalFlip(false)) PublishLocal(new ViewportHorizontalFlipChange(ViewportId, false, ViewportStateChangeOrigin.Local));
            if (_transformState.SetVerticalFlip(false)) PublishLocal(new ViewportVerticalFlipChange(ViewportId, false, ViewportStateChangeOrigin.Local));
        }

        public void ResetPan()
        {
            if (_transformState.ResetPan()) PublishLocal(new ViewportPanChange(ViewportId, PanOffsetX, PanOffsetY, ViewportStateChangeOrigin.Local));
        }

        public void ResetRotation()
        {
            if (_transformState.ResetRotation()) PublishLocal(new ViewportRotationChange(ViewportId, Rotation, ViewportStateChangeOrigin.Local));
        }

        public void ResetViewTransform() => ResetViewTransformCore(true);

        public void ResetWindowLevel() => ApplyWindowLevel(null, null, true);

        public void RotateLeft()
        {
            if (_transformState.RotateLeft()) PublishLocal(new ViewportRotationChange(ViewportId, Rotation, ViewportStateChangeOrigin.Local));
        }

        public void RotateRight()
        {
            if (_transformState.RotateRight()) PublishLocal(new ViewportRotationChange(ViewportId, Rotation, ViewportStateChangeOrigin.Local));
        }

        public void SelectMeasurement(ViewportMeasurementViewModel? measurement)
        {
            if (measurement != null && !Measurements.Contains(measurement)) return;
            SelectedMeasurement = measurement;
        }

        public void SetActiveMeasurementType(MeasurementType measurementType)
        {
            if (measurementType is not (MeasurementType.Length or MeasurementType.Angle or MeasurementType.Ellipse or MeasurementType.Rectangle or MeasurementType.Polygon or MeasurementType.Freehand or MeasurementType.Annotation))
            {
                throw new ArgumentOutOfRangeException(nameof(measurementType), measurementType, "The measurement type is not supported.");
            }

            CancelEllipseEdit();
            CancelRectangleEdit();
            CompletePolygonEdit(cancel: true);

            if (_activeMeasurementType == measurementType)
            {
                return;
            }

            _activeMeasurementType = measurementType;
            _measurementState.SetMeasurementType(measurementType);
            ResetMeasurementDraft();
            RaisePropertyChanged(nameof(ActiveMeasurementType));
        }

        public void SetActiveTool(ImagingTool activeTool)
        {
            if (ActiveTool != activeTool) { CancelEllipseEdit(); CancelRectangleEdit(); }
            ActiveTool = activeTool;
        }

        public void SetCurrentPixel(int pixelX, int pixelY, double value)
        {
            CurrentPixelX = pixelX;
            CurrentPixelY = pixelY;
            CurrentPixelValue = value;
        }

        public void SetImagePositions(SeriesInfo? series, IReadOnlyList<DicomImagePosition> imagePositions)
        {
            // A newly assigned series starts from a predictable fit-to-view state without changing persisted imaging data.
            ResetViewTransformCore(false);
            ClearMeasurements();
            ClearCurrentPixel();

            Series = series;
            ImagePositions = imagePositions ?? [];
            SeriesFiles = [.. ImagePositions.Select(position => position.FilePath).Distinct(StringComparer.OrdinalIgnoreCase)];
            SliceCount = ImagePositions.Count > 0 ? ImagePositions.Count : Math.Max(1, series?.ImageCount ?? 1);

            CurrentDicomFrame = null;
            CurrentImage = null;

            SetSlice(1);

            if (series == null)
            {
                CurrentFileName = null;
                CurrentFilePath = null;
            }
        }

        public bool SetLocalSlice(int slice)
        {
            var changed = SetSliceCore(slice);
            if (changed) PublishLocal(new ViewportSliceChange(ViewportId, CurrentSlice, ViewportStateChangeOrigin.Local));
            return changed;
        }

        public void SetPan(double panOffsetX, double panOffsetY)
        {
            if (_transformState.SetPan(panOffsetX, panOffsetY)) PublishLocal(new ViewportPanChange(ViewportId, PanOffsetX, PanOffsetY, ViewportStateChangeOrigin.Local));
        }

        public void SetSeries(SeriesInfo? series, IReadOnlyList<string> files) => SetImagePositions(series, files?.Select(filePath => new DicomImagePosition(filePath, null, 0, 1)).ToArray() ?? []);

        public void SetSlice(int slice) => SetSliceCore(slice);

        public void SetWindowLevel(double? windowCenter, double? windowWidth) => ApplyWindowLevel(windowCenter, windowWidth, true);

        public void SetZoomAndPan(double zoomFactor, double panOffsetX, double panOffsetY)
        {
            var (ZoomChanged, PanChanged) = _transformState.SetZoomAndPan(zoomFactor, panOffsetX, panOffsetY);
            if (ZoomChanged) PublishLocal(new ViewportZoomChange(ViewportId, ZoomFactor, ViewportStateChangeOrigin.Local));
            if (PanChanged) PublishLocal(new ViewportPanChange(ViewportId, PanOffsetX, PanOffsetY, ViewportStateChangeOrigin.Local));
        }

        public void UpdateMeasurementDraft(double imageX, double imageY)
        {
            if (ActiveMeasurementDraft == null) return;
            _measurementState.SetPreviewPoint(imageX, imageY);
            ActiveMeasurementDraft.SetPreviewPoint(imageX, imageY);
            RaiseMeasurementPropertiesChanged();
        }

        public void ZoomIn()
        {
            if (_transformState.ZoomIn()) PublishLocal(new ViewportZoomChange(ViewportId, ZoomFactor, ViewportStateChangeOrigin.Local));
        }

        public void ZoomOut()
        {
            if (_transformState.ZoomOut()) PublishLocal(new ViewportZoomChange(ViewportId, ZoomFactor, ViewportStateChangeOrigin.Local));
        }

        internal bool BeginAnnotationMove(Point hostPoint, ViewportImageGeometry geometry)
        {
            if (SelectedMeasurement is not { MeasurementType: MeasurementType.Annotation, IsComplete: true } measurement) return false;
            Point imagePoint = geometry.HostPointToImagePoint(hostPoint);
            measurement.BeginAnnotationEdit();
            _annotationEditMeasurement = measurement;
            _annotationEditStartImage = imagePoint;
            _annotationEditStartLocation = new Point(measurement.AnnotationImageX, measurement.AnnotationImageY);
            return true;
        }

        internal void CancelAnnotationEdit()
        {
            _annotationEditMeasurement?.CancelAnnotationEdit();
            _annotationEditMeasurement = null;
            RaiseMeasurementPropertiesChanged();
        }

        internal void CompleteAnnotationEdit()
        {
            _annotationEditMeasurement?.CompleteAnnotationEdit();
            _annotationEditMeasurement = null;
            RaiseMeasurementPropertiesChanged();
        }

        internal void UpdateAnnotationMove(Point hostPoint, ViewportImageGeometry geometry)
        {
            if (_annotationEditMeasurement is null || CurrentDicomFrame is null) return;
            Point current = geometry.HostPointToImagePoint(hostPoint);
            double x = Math.Clamp(_annotationEditStartLocation.X + current.X - _annotationEditStartImage.X, 0, CurrentDicomFrame.Width - 1);
            double y = Math.Clamp(_annotationEditStartLocation.Y + current.Y - _annotationEditStartImage.Y, 0, CurrentDicomFrame.Height - 1);
            _annotationEditMeasurement.MoveAnnotation(new Point2D { X = x, Y = y });
        }

        internal bool BeginEllipseEdit(EllipseInteractionMode mode, EllipseResizeHandle resizeHandle, Point hostPoint, ViewportImageGeometry geometry)
        {
            if (mode == EllipseInteractionMode.None || SelectedMeasurement is not { MeasurementType: MeasurementType.Ellipse, IsComplete: true } measurement || measurement.EllipseData is not { } data) return false;
            Point imagePoint = geometry.HostPointToImagePoint(hostPoint);
            if (!double.IsFinite(imagePoint.X) || !double.IsFinite(imagePoint.Y)) return false;
            _ellipseEditGeometry = EllipseOverlayGeometry.Create(data);
            _ellipseEditMeasurement = measurement;
            _ellipseInteractionMode = mode;
            _activeEllipseResizeHandle = resizeHandle;
            _ellipseEditStartImage = imagePoint;
            _ellipseRotateStartVector = new Point(imagePoint.X - _ellipseEditGeometry.CenterImage.X, imagePoint.Y - _ellipseEditGeometry.CenterImage.Y);
            measurement.BeginEllipseEdit(mode);
            RaisePropertyChanged(nameof(IsEllipseEditing));
            return true;
        }

        internal bool BeginPolygonEdit(PolygonInteractionMode mode, int vertexIndex, Point hostPoint, ViewportImageGeometry geometry)
        {
            if (mode == PolygonInteractionMode.None || SelectedMeasurement?.PolygonData is not { } data) return false;
            _polygonEditMeasurement = SelectedMeasurement;
            _polygonEditGeometry = PolygonOverlayGeometry.FromData(data);
            _polygonInteractionMode = mode; _activePolygonVertexIndex = vertexIndex;
            _polygonEditStartImage = geometry.HostPointToImagePoint(hostPoint);
            _polygonEditMeasurement.BeginPolygonEdit();
            return true;
        }

        internal bool BeginRectangleEdit(RectangleInteractionMode mode, RectangleResizeHandle resizeHandle, Point hostPoint, ViewportImageGeometry geometry)
        {
            if (mode == RectangleInteractionMode.None || SelectedMeasurement is not { MeasurementType: MeasurementType.Rectangle, IsComplete: true } measurement || measurement.RectangleData is not { } data) return false;
            Point imagePoint = geometry.HostPointToImagePoint(hostPoint);
            if (!double.IsFinite(imagePoint.X) || !double.IsFinite(imagePoint.Y)) return false;
            _rectangleEditGeometry = RectangleOverlayGeometry.Create(data);
            _rectangleEditMeasurement = measurement;
            _rectangleInteractionMode = mode;
            _activeRectangleResizeHandle = resizeHandle;
            _rectangleEditStartImage = imagePoint;
            _rectangleRotateStartVector = new Point(imagePoint.X - _rectangleEditGeometry.CenterImage.X, imagePoint.Y - _rectangleEditGeometry.CenterImage.Y);
            measurement.BeginRectangleEdit(mode);
            RaisePropertyChanged(nameof(IsRectangleEditing));
            return true;
        }

        internal void CancelEllipseEdit()
        {
            if (_ellipseEditMeasurement is not { } measurement) return;
            measurement.CancelEllipseEdit();
            measurement.RefreshEllipseStatistics(CurrentDicomFrame);
            ClearEllipseEditState();
            RaiseMeasurementPropertiesChanged();
        }

        internal void CancelRectangleEdit()
        {
            if (_rectangleEditMeasurement is not { } measurement) return;
            measurement.CancelRectangleEdit();
            measurement.RefreshEllipseStatistics(CurrentDicomFrame);
            measurement.RefreshRectangleStatistics(CurrentDicomFrame);
            ClearRectangleEditState();
        }

        internal void CompleteEllipseEdit()
        {
            ViewportMeasurementViewModel? measurement = _ellipseEditMeasurement;
            if (measurement is null) return;
            bool changed = measurement.CompleteEllipseEdit();
            ClearEllipseEditState();
            if (!changed) return;
            measurement.RefreshEllipseStatistics(CurrentDicomFrame);
            RaiseMeasurementPropertiesChanged();
        }

        internal void CompletePolygonEdit(bool cancel)
        {
            if (_polygonEditMeasurement is null) return;

            if (cancel)
            {
                _polygonEditMeasurement.CancelPolygonEdit();
                _polygonEditMeasurement.SetDicomFrameContext(CurrentDicomFrame);
            }
            else if (_polygonEditMeasurement.CompletePolygonEdit())
            {
                // Recalculate once from the committed canonical geometry to guarantee consistent persisted and displayed values.
                _polygonEditMeasurement.SetDicomFrameContext(CurrentDicomFrame);
            }

            _polygonEditMeasurement = null;
            _polygonEditGeometry = null;
            _polygonInteractionMode = PolygonInteractionMode.None;
            _activePolygonVertexIndex = -1;

            RaiseMeasurementPropertiesChanged();
        }

        internal void CompleteRectangleEdit()
        {
            ViewportMeasurementViewModel? measurement = _rectangleEditMeasurement;
            if (measurement is null) return;
            bool changed = measurement.CompleteRectangleEdit();
            ClearRectangleEditState();
            if (changed) { measurement.RefreshEllipseStatistics(CurrentDicomFrame); measurement.RefreshRectangleStatistics(CurrentDicomFrame); }
        }

        internal ViewportMeasurementViewModel? SelectAnnotationAt(Point hostPoint, ViewportImageGeometry geometry, double hitTolerance)
        {
            ViewportMeasurementViewModel? hit = null;
            for (int index = Measurements.Count - 1; index >= 0; index--)
            {
                ViewportMeasurementViewModel measurement = Measurements[index];
                if (measurement.MeasurementType != MeasurementType.Annotation || string.IsNullOrWhiteSpace(measurement.AnnotationText)) continue;
                Point anchor = geometry.ImagePointToHostPoint(measurement.AnnotationImageX, measurement.AnnotationImageY);
                Size labelSize = MeasureAnnotationText(measurement.AnnotationText);
                if (AnnotationOverlayGeometry.Create(anchor, labelSize, new Size(geometry.OffsetX + geometry.DisplayedWidth, geometry.OffsetY + geometry.DisplayedHeight)).Contains(hostPoint, hitTolerance)) { hit = measurement; break; }
            }
            SelectMeasurement(hit);
            return hit;
        }

        private static Size MeasureAnnotationText(string text)
        {
            var formatted = new FormattedText(text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13.0, Brushes.White, 1.0) { MaxTextWidth = AnnotationOverlayGeometry.MaximumLabelWidth - AnnotationOverlayGeometry.TextHorizontalPadding * 2.0 };
            return new Size(formatted.Width, formatted.Height);
        }

        internal ViewportMeasurementViewModel? SelectEllipseAt(Point hostPoint, ViewportImageGeometry geometry, double hitTolerance)
        {
            ViewportMeasurementViewModel? hitMeasurement = null;

            // Reverse iteration preserves the visible stacking order and makes overlapping ROI selection deterministic.
            for (int index = Measurements.Count - 1; index >= 0; index--)
            {
                ViewportMeasurementViewModel measurement = Measurements[index];

                if (measurement.MeasurementType != MeasurementType.Ellipse || !measurement.IsComplete || measurement.EllipseData is not { } data) continue;
                if (!EllipseOverlayGeometry.Create(data).IsNearContour(hostPoint, geometry, hitTolerance)) continue;

                hitMeasurement = measurement;
                break;
            }

            SelectMeasurement(hitMeasurement);
            return hitMeasurement;
        }

        internal ViewportMeasurementViewModel? SelectPolygonAt(Point hostPoint, ViewportImageGeometry geometry, double hitTolerance)
        {
            ViewportMeasurementViewModel? hit = null;
            Point imagePoint = geometry.HostPointToImagePoint(hostPoint);
            double imageTolerance = hitTolerance / geometry.Scale;
            for (int index = Measurements.Count - 1; index >= 0; index--)
            {
                ViewportMeasurementViewModel measurement = Measurements[index];
                if (measurement.MeasurementType != MeasurementType.Polygon || measurement.PolygonData is not { } data) continue;
                PolygonOverlayGeometry polygon = PolygonOverlayGeometry.FromData(data);
                if (polygon.FindVertex(imagePoint, imageTolerance) >= 0 || polygon.IsNearContour(imagePoint, imageTolerance) || polygon.ContainsImagePoint(imagePoint)) { hit = measurement; break; }
            }
            SelectMeasurement(hit);
            return hit;
        }

        internal ViewportMeasurementViewModel? SelectRectangleAt(Point hostPoint, ViewportImageGeometry geometry, double hitTolerance)
        {
            ViewportMeasurementViewModel? hitMeasurement = null;
            for (int index = Measurements.Count - 1; index >= 0; index--)
            {
                ViewportMeasurementViewModel measurement = Measurements[index];
                if (measurement.MeasurementType != MeasurementType.Rectangle || !measurement.IsComplete || measurement.RectangleData is not { } data) continue;
                if (RectangleOverlayGeometry.Create(data).IsNearContour(hostPoint, geometry, hitTolerance))
                {
                    hitMeasurement = measurement;
                    break;
                }
            }
            SelectMeasurement(hitMeasurement);
            return hitMeasurement;
        }

        internal bool TryGetEllipseInteractionTarget(Point hostPoint, ViewportImageGeometry geometry, double hitTolerance, out EllipseInteractionMode mode, out EllipseResizeHandle resizeHandle)
        {
            mode = EllipseInteractionMode.None;
            resizeHandle = default;

            if (SelectedMeasurement is not { MeasurementType: MeasurementType.Ellipse, IsComplete: true, EllipseData: { } data }) return false;

            EllipseOverlayGeometry ellipse = EllipseOverlayGeometry.Create(data);
            EllipseHandleLayout handles = EllipseHandleLayout.Create(ellipse, geometry);

            if (handles.TryHit(hostPoint, hitTolerance, out mode, out resizeHandle)) return true;
            if (!geometry.ContainsHostPoint(hostPoint)) return false;
            if (!ellipse.ContainsImagePoint(geometry.HostPointToImagePoint(hostPoint))) return false;

            mode = EllipseInteractionMode.Move;
            return true;
        }

        internal bool TryGetPolygonInteractionTarget(Point hostPoint, ViewportImageGeometry geometry, double hitTolerance, out PolygonInteractionMode mode, out int vertexIndex)
        {
            mode = PolygonInteractionMode.None; vertexIndex = -1;
            if (SelectedMeasurement?.PolygonData is not { } data) return false;
            PolygonOverlayGeometry polygon = PolygonOverlayGeometry.FromData(data);
            Point imagePoint = geometry.HostPointToImagePoint(hostPoint);
            double imageTolerance = hitTolerance / geometry.Scale;
            vertexIndex = polygon.FindVertex(imagePoint, imageTolerance);
            if (vertexIndex >= 0) { mode = PolygonInteractionMode.Vertex; return true; }
            if (polygon.IsNearContour(imagePoint, imageTolerance) || polygon.ContainsImagePoint(imagePoint)) { mode = PolygonInteractionMode.Move; return true; }
            return false;
        }

        internal bool TryGetRectangleInteractionTarget(Point hostPoint, ViewportImageGeometry geometry, double hitTolerance, out RectangleInteractionMode mode, out RectangleResizeHandle resizeHandle)
        {
            mode = RectangleInteractionMode.None;
            resizeHandle = default;
            if (SelectedMeasurement is not { MeasurementType: MeasurementType.Rectangle, IsComplete: true, RectangleData: { } data }) return false;
            RectangleOverlayGeometry rectangle = RectangleOverlayGeometry.Create(data);
            RectangleHandleLayout handles = RectangleHandleLayout.Create(rectangle, geometry);
            if (handles.TryHit(hostPoint, hitTolerance, out mode, out resizeHandle)) return true;
            if (!geometry.ContainsHostPoint(hostPoint)) return false;
            if (!rectangle.ContainsImagePoint(geometry.HostPointToImagePoint(hostPoint))) return false;
            mode = RectangleInteractionMode.Move;
            return true;
        }

        internal void UpdateEllipseEdit(Point hostPoint, ViewportImageGeometry geometry)
        {
            if (_ellipseEditMeasurement is null || _ellipseEditGeometry is null) return;

            Point imagePoint = geometry.HostPointToImagePoint(hostPoint);
            if (!double.IsFinite(imagePoint.X) || !double.IsFinite(imagePoint.Y)) return;

            try
            {
                EllipseMeasurementData updated = _ellipseInteractionMode switch
                {
                    EllipseInteractionMode.Move => _ellipseEditGeometry.Move(new Vector(imagePoint.X - _ellipseEditStartImage.X, imagePoint.Y - _ellipseEditStartImage.Y)),

                    EllipseInteractionMode.Resize => _ellipseEditGeometry.Resize(_activeEllipseResizeHandle, imagePoint),

                    EllipseInteractionMode.Rotate => _ellipseEditGeometry.Rotate(_ellipseRotateStartVector, new Point(imagePoint.X - _ellipseEditGeometry.CenterImage.X, imagePoint.Y - _ellipseEditGeometry.CenterImage.Y)),

                    _ => _ellipseEditMeasurement.EllipseData ?? throw new InvalidOperationException("The ellipse edit geometry is unavailable.")
                };

                _ellipseEditMeasurement.UpdateEllipseEdit(updated);

                // Keep overlay, measurement list and selected-measurement details synchronized during the drag.
                _ellipseEditMeasurement.RefreshEllipseStatistics(CurrentDicomFrame);
                RaiseMeasurementPropertiesChanged();
            }
            catch (ArgumentException)
            {
                return;
            }
        }

        internal void UpdatePolygonEdit(Point hostPoint, ViewportImageGeometry geometry)
        {
            if (_polygonEditMeasurement is null || _polygonEditGeometry is null) return;

            Point imagePoint = geometry.HostPointToImagePoint(hostPoint);

            try
            {
                PolygonOverlayGeometry updatedGeometry = _polygonInteractionMode == PolygonInteractionMode.Vertex ? _polygonEditGeometry.MoveVertex(_activePolygonVertexIndex, imagePoint) : _polygonEditGeometry.Move(imagePoint.X - _polygonEditStartImage.X, imagePoint.Y - _polygonEditStartImage.Y);

                _polygonEditMeasurement.UpdatePolygonEdit(updatedGeometry.ToData());

                // Recalculate all derived values from the current valid preview geometry so the overlay and properties panel remain live.
                _polygonEditMeasurement.SetDicomFrameContext(CurrentDicomFrame);

                RaiseMeasurementPropertiesChanged();
            }
            catch (ArgumentException)
            {
                // A transient pointer position may create a duplicate vertex, zero-area polygon, or self-intersection. Keep the last valid preview instead of terminating the WPF input route.
            }
        }

        internal void UpdateRectangleEdit(Point hostPoint, ViewportImageGeometry geometry)
        {
            if (_rectangleEditMeasurement is null || _rectangleEditGeometry is null) return;
            Point imagePoint = geometry.HostPointToImagePoint(hostPoint);
            if (!double.IsFinite(imagePoint.X) || !double.IsFinite(imagePoint.Y)) return;
            try
            {
                RectangleMeasurementData updated = _rectangleInteractionMode switch
                {
                    RectangleInteractionMode.Move => _rectangleEditGeometry.Move(new Vector(imagePoint.X - _rectangleEditStartImage.X, imagePoint.Y - _rectangleEditStartImage.Y)),
                    RectangleInteractionMode.Resize => _rectangleEditGeometry.Resize(_activeRectangleResizeHandle, imagePoint),
                    RectangleInteractionMode.Rotate => _rectangleEditGeometry.Rotate(_rectangleRotateStartVector, new Point(imagePoint.X - _rectangleEditGeometry.CenterImage.X, imagePoint.Y - _rectangleEditGeometry.CenterImage.Y)),
                    _ => _rectangleEditGeometry.ToData()
                };
                _rectangleEditMeasurement.UpdateRectangleEdit(updated);
            }
            catch (ArgumentException)
            {
                return;
            }
        }

        private bool ApplyWindowLevel(double? windowCenter, double? windowWidth, bool publish)
        {
            if (windowCenter.HasValue != windowWidth.HasValue) throw new ArgumentException("Window center and width must either both be set or both be null.");
            if (windowCenter.HasValue && !double.IsFinite(windowCenter.Value)) throw new ArgumentOutOfRangeException(nameof(windowCenter));
            if (windowWidth.HasValue && (!double.IsFinite(windowWidth.Value) || windowWidth.Value <= 0.0)) throw new ArgumentOutOfRangeException(nameof(windowWidth));
            var centerChanged = _windowCenter != windowCenter;
            var widthChanged = _windowWidth != windowWidth;
            if (!centerChanged && !widthChanged) return false;
            // Commit the pair before notifying observers so rendering never sees a mixed window/level state.
            _windowCenter = windowCenter;
            _windowWidth = windowWidth;
            if (centerChanged) RaisePropertyChanged(nameof(WindowCenter));
            if (widthChanged) RaisePropertyChanged(nameof(WindowWidth));
            RaisePropertyChanged(nameof(WindowDisplayText));
            if (publish) PublishLocal(new ViewportWindowLevelChange(ViewportId, WindowCenter, WindowWidth, ViewportStateChangeOrigin.Local));
            return true;
        }

        private void BindMeasurementsToCurrentInstance()
        {
            if (Series is null || string.IsNullOrWhiteSpace(CurrentFilePath))
            {
                _measurementInstanceKey = null;
                Measurements = [];
                return;
            }

            _measurementInstanceKey = _measurementInstanceResolver.Resolve(Series, CurrentFilePath, CurrentImagePosition?.FrameIndex ?? 0);
            Measurements = _measurementSessionStore.GetMeasurements(_measurementInstanceKey);
            foreach (var measurement in Measurements)
            {
                measurement.SetDicomFrameContext(CurrentDicomFrame);
                measurement.RefreshEllipseStatistics(CurrentDicomFrame);
                measurement.RefreshRectangleStatistics(CurrentDicomFrame);
            }
        }

        private void ClearEllipseEditState()
        {
            _ellipseEditMeasurement = null; _ellipseEditGeometry = null; _ellipseInteractionMode = EllipseInteractionMode.None; _activeEllipseResizeHandle = default;
            RaisePropertyChanged(nameof(IsEllipseEditing));
        }

        private void ClearRectangleEditState()
        {
            _rectangleEditMeasurement = null; _rectangleEditGeometry = null; _rectangleInteractionMode = RectangleInteractionMode.None; _activeRectangleResizeHandle = default;
            RaisePropertyChanged(nameof(IsRectangleEditing));
        }

        private void OnTransformStatePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs eventArgs)
        {
            if (string.IsNullOrWhiteSpace(eventArgs.PropertyName))
            {
                RaisePropertyChanged(nameof(ZoomFactor));
                RaisePropertyChanged(nameof(PanOffsetX));
                RaisePropertyChanged(nameof(PanOffsetY));
                RaisePropertyChanged(nameof(CanZoomIn));
                RaisePropertyChanged(nameof(CanZoomOut));
                return;
            }

            RaisePropertyChanged(eventArgs.PropertyName);
        }

        private void PublishLocal(ViewportStateChange change) => ViewportStateChanged?.Invoke(this, new ViewportStateChangedEventArgs(change));

        private void RaiseMeasurementPropertiesChanged()
        {
            RaisePropertyChanged(nameof(MeasurementDisplayText));
            RaisePropertyChanged(nameof(ActiveMeasurementDraft));
            RaisePropertyChanged(nameof(Measurements));
            RaisePropertyChanged(nameof(SelectedMeasurement));
        }

        private void ResetMeasurementDraft()
        {
            ActiveMeasurementDraft = null;
            _measurementState.Clear();
        }

        private void ResetViewTransformCore(bool publish)
        {
            var before = _transformState.Snapshot;
            _transformState.SetZoom(ViewportImageGeometryCalculator.DefaultZoomFactor);
            _transformState.SetPan(0.0, 0.0);
            _transformState.SetRotation(ViewportRotation.None);
            _transformState.SetHorizontalFlip(false);
            _transformState.SetVerticalFlip(false);
            if (!publish) return;
            if (before.ZoomFactor != ZoomFactor) PublishLocal(new ViewportZoomChange(ViewportId, ZoomFactor, ViewportStateChangeOrigin.Local));
            if (before.PanOffsetX != PanOffsetX || before.PanOffsetY != PanOffsetY) PublishLocal(new ViewportPanChange(ViewportId, PanOffsetX, PanOffsetY, ViewportStateChangeOrigin.Local));
            if (before.Rotation != Rotation) PublishLocal(new ViewportRotationChange(ViewportId, Rotation, ViewportStateChangeOrigin.Local));
            if (before.IsFlippedHorizontally != IsFlippedHorizontally) PublishLocal(new ViewportHorizontalFlipChange(ViewportId, IsFlippedHorizontally, ViewportStateChangeOrigin.Local));
            if (before.IsFlippedVertically != IsFlippedVertically) PublishLocal(new ViewportVerticalFlipChange(ViewportId, IsFlippedVertically, ViewportStateChangeOrigin.Local));
        }

        private bool SetSliceCore(int slice)
        {
            if (CurrentSlice != slice) { CancelEllipseEdit(); CancelRectangleEdit(); }
            var previousSlice = CurrentSlice;
            if (SliceCount <= 0)
            {
                SliceCount = 1;
            }

            if (slice < 1)
            {
                slice = 1;
            }

            if (slice > SliceCount)
            {
                slice = SliceCount;
            }

            if (CurrentSlice != slice)
            {
                CurrentDicomFrame = null;
                CurrentImage = null;

                ClearCurrentPixel();
                SelectedMeasurement = null;
                ResetMeasurementDraft();
            }

            CurrentSlice = slice;

            UpdateCurrentFile();
            BindMeasurementsToCurrentInstance();
            return previousSlice != CurrentSlice;
        }

        private void UpdateCurrentFile()
        {
            var imagePosition = CurrentImagePosition;

            if (imagePosition == null)
            {
                CurrentFileName = null;
                CurrentFilePath = null;
                return;
            }

            CurrentFilePath = imagePosition.FilePath;
            CurrentFileName = Path.GetFileName(imagePosition.FilePath);
        }
    }
}