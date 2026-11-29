using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Core.Mvvm;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System;
using System.Globalization;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed class ViewportMeasurementViewModel : ViewModelBase
    {
        private readonly DateTime _createdAtUtc;
        private readonly Guid _entityId;
        private readonly double _point1ImageX, _point1ImageY;
        private string? _description, _title;
        private double? _vertexImageX, _vertexImageY, _point2ImageX, _point2ImageY, _pixelSpacingX, _pixelSpacingY, _previewPointImageX, _previewPointImageY;
        private int? _frameIndex;
        private RectangleMeasurementData? _rectangleData, _rectangleEditSnapshot;
        private RectangleRoiStatistics _rectangleStatistics;
        private bool _rectangleStatisticsIsCt, _isRectangleEditing;
        private AngleMeasurementMode _angleMode = AngleMeasurementMode.Inner;
        private bool _isSelected;
        private DateTime? _modifiedAtUtc;

        public ViewportMeasurementViewModel(double startImageX, double startImageY) : this(Guid.NewGuid(), MeasurementType.Length, new Point2D { X = startImageX, Y = startImageY }, DateTime.UtcNow, null)
        {
        }

        private ViewportMeasurementViewModel(Guid entityId, MeasurementType measurementType, Point2D point1, DateTime createdAtUtc, DateTime? modifiedAtUtc, AngleMeasurementMode angleMode = AngleMeasurementMode.Inner)
        {
            if (entityId == Guid.Empty) throw new ArgumentException("The measurement entity ID must not be empty.", nameof(entityId));
            ValidatePoint(point1, nameof(point1));
            if (measurementType is not (MeasurementType.Length or MeasurementType.Angle or MeasurementType.Rectangle)) throw new ArgumentOutOfRangeException(nameof(measurementType), measurementType, "The measurement type is not supported by this view model.");
            if (angleMode is not (AngleMeasurementMode.Inner or AngleMeasurementMode.Reflex)) throw new ArgumentOutOfRangeException(nameof(angleMode), angleMode, "The angle mode is not supported.");
            _entityId = entityId;
            MeasurementType = measurementType;
            _point1ImageX = point1.X;
            _point1ImageY = point1.Y;
            _angleMode = angleMode;
            _createdAtUtc = NormalizeUtc(createdAtUtc);
            _modifiedAtUtc = modifiedAtUtc.HasValue ? NormalizeUtc(modifiedAtUtc.Value) : null;
        }

        public DateTime CreatedAt => _createdAtUtc;
        public DateTime CreatedAtUtc => _createdAtUtc;
        public double? RectangleAverage => _rectangleStatistics.HasValues ? _rectangleStatistics.Average : null;
        public int RectanglePixelCount => _rectangleStatistics.PixelCount;
        public double? RectangleMinimum => _rectangleStatistics.HasValues ? _rectangleStatistics.Minimum : null;
        public double? RectangleMaximum => _rectangleStatistics.HasValues ? _rectangleStatistics.Maximum : null;
        public double? RectangleOrientationDegrees => MeasurementType == MeasurementType.Rectangle ? _rectangleData?.RotationDegrees : null;
        public bool HasRectangleStatistics => _rectangleStatistics.HasValues;
        public bool IsRectangleEditing => _isRectangleEditing;
        public AngleMeasurementMode AngleMode
        {
            get => _angleMode;
            set
            {
                if (MeasurementType != MeasurementType.Angle) throw new InvalidOperationException("Only angle measurements have an angle mode.");
                if (value is not (AngleMeasurementMode.Inner or AngleMeasurementMode.Reflex)) throw new ArgumentOutOfRangeException(nameof(value), value, "The angle mode is not supported.");
                if (!SetProperty(ref _angleMode, value)) return;
                RaiseAngleModePropertiesChanged();
                Touch();
            }
        }
        public string? Description { get => _description; set { if (SetProperty(ref _description, value)) Touch(); } }
        public string DisplayTitle => !string.IsNullOrWhiteSpace(Title) ? Title : MeasurementType switch { MeasurementType.Angle => Resources.Measurement_AngleDefaultTitle, MeasurementType.Rectangle => GetLocalizedResource("Measurement_RectangleDefaultTitle"), _ => DistanceMillimeters.HasValue ? string.Format(CultureInfo.CurrentCulture, Resources.Measurement_DefaultTitleMillimeterFormat, DistanceMillimeters.Value) : DistancePixels.HasValue ? string.Format(CultureInfo.CurrentCulture, Resources.Measurement_DefaultTitlePixelFormat, DistancePixels.Value) : Resources.Measurement_DefaultTitle };
        public double? DistanceMillimeters => MeasurementType == MeasurementType.Length && IsComplete && HasPixelSpacing ? CalculateDistance(Point1ImageX, Point1ImageY, Point2ImageX!.Value, Point2ImageY!.Value, PixelSpacingX!.Value, PixelSpacingY!.Value) : null;
        public double? DistancePixels => MeasurementType == MeasurementType.Length && IsComplete ? CalculateDistance(Point1ImageX, Point1ImageY, Point2ImageX!.Value, Point2ImageY!.Value, 1, 1) : null;
        public double? EndImageX => MeasurementType == MeasurementType.Length ? Point2ImageX : null;
        public double? EndImageY => MeasurementType == MeasurementType.Length ? Point2ImageY : null;
        public double? InnerAngleDegrees => MeasurementType == MeasurementType.Angle && IsComplete ? CalculateAngle(Point1ImageX, Point1ImageY, VertexImageX!.Value, VertexImageY!.Value, Point2ImageX!.Value, Point2ImageY!.Value, PixelSpacingX, PixelSpacingY) : null;
        public double? ReflexAngleDegrees => InnerAngleDegrees is double innerAngle ? 360.0 - innerAngle : null;
        public double? AngleDegrees => AngleMode == AngleMeasurementMode.Reflex ? ReflexAngleDegrees : InnerAngleDegrees;
        public bool IsInnerAngle => MeasurementType == MeasurementType.Angle && AngleMode == AngleMeasurementMode.Inner;
        public bool IsReflexAngle => MeasurementType == MeasurementType.Angle && AngleMode == AngleMeasurementMode.Reflex;
        public bool HasPixelSpacing => PixelSpacingX is > 0 && PixelSpacingY is > 0 && double.IsFinite(PixelSpacingX.Value) && double.IsFinite(PixelSpacingY.Value);
        public bool HasPreviewEndPoint => HasPreviewPoint;
        public bool HasPreviewPoint => PreviewPointImageX.HasValue && PreviewPointImageY.HasValue;
        public Guid Id => _entityId;
        public bool IsComplete => MeasurementType switch
        {
            MeasurementType.Length => Point2ImageX.HasValue && Point2ImageY.HasValue,
            MeasurementType.Angle => VertexImageX.HasValue && VertexImageY.HasValue && Point2ImageX.HasValue && Point2ImageY.HasValue && TryCalculateAngle(Point1ImageX, Point1ImageY, VertexImageX.Value, VertexImageY.Value, Point2ImageX.Value, Point2ImageY.Value, PixelSpacingX, PixelSpacingY, out _),
            MeasurementType.Rectangle => _rectangleData is not null,
            _ => false
        };
        public bool IsDraft => !IsComplete;
        public bool IsSelected { get => _isSelected; set { if (SetProperty(ref _isSelected, value)) RaisePropertyChanged(nameof(RectangleOverlayLabelText)); } }
        public string LabelText => MeasurementType == MeasurementType.Rectangle ? RectangleSummaryText : MeasurementType == MeasurementType.Angle ? AngleDegrees.HasValue ? string.Format(CultureInfo.CurrentCulture, Resources.Measurement_LabelAngleFormat, AngleDegrees.Value) : string.Empty : DistanceMillimeters.HasValue ? string.Format(CultureInfo.CurrentCulture, Resources.Measurement_LabelMillimeterFormat, DistanceMillimeters.Value) : DistancePixels.HasValue ? string.Format(CultureInfo.CurrentCulture, Resources.Measurement_LabelPixelFormat, DistancePixels.Value) : string.Empty;
        public double RectangleWidth => _rectangleData?.Width ?? 0;
        public double RectangleHeight => _rectangleData?.Height ?? 0;
        public string RectangleWidthText => _rectangleData is null ? string.Empty : HasPixelSpacing ? string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleDimensionMmFormat"), _rectangleData.Width * PixelSpacingX!.Value) : string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleDimensionPxFormat"), _rectangleData.Width);
        public string RectangleHeightText => _rectangleData is null ? string.Empty : HasPixelSpacing ? string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleDimensionMmFormat"), _rectangleData.Height * PixelSpacingY!.Value) : string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleDimensionPxFormat"), _rectangleData.Height);
        public string RectangleDimensionsText => _rectangleData is null ? string.Empty : HasPixelSpacing ? string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleDimensionsMmFormat"), _rectangleData.Width * PixelSpacingX!.Value, _rectangleData.Height * PixelSpacingY!.Value, _rectangleData.RotationDegrees) : string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleDimensionsPxFormat"), _rectangleData.Width, _rectangleData.Height, _rectangleData.RotationDegrees);
        public string RectangleOrientationText => _rectangleData is null ? string.Empty : string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleOrientationFormat"), _rectangleData.RotationDegrees);
        public string RectangleMinimumText => RectangleMinimum.HasValue ? FormatStatistic(RectangleMinimum.Value) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable");
        public string RectangleMaximumText => RectangleMaximum.HasValue ? FormatStatistic(RectangleMaximum.Value) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable");
        public string RectangleAverageText => RectangleAverage.HasValue ? FormatStatistic(RectangleAverage.Value) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable");
        public string RectangleStatisticsDetailsText => HasRectangleStatistics ? string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleStatisticsDetailsFormat"), RectanglePixelCount, RectangleMinimumText, RectangleMaximumText, RectangleAverageText) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable");
        /// <summary>Gets the rectangle center's image column, with the top-left pixel center at X = 0.</summary>
        public double? RectangleCenterImageX => _rectangleData?.Center.X;

        /// <summary>Gets the rectangle center's image row, with the top-left pixel center at Y = 0.</summary>
        public double? RectangleCenterImageY => _rectangleData?.Center.Y;

        public string RectangleImagePositionXText => RectangleCenterImageX.HasValue ? string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleImagePositionFormat"), RectangleCenterImageX.Value) : string.Empty;
        public string RectangleImagePositionYText => RectangleCenterImageY.HasValue ? string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleImagePositionFormat"), RectangleCenterImageY.Value) : string.Empty;
        public int? FrameIndex { get => _frameIndex; private set => SetProperty(ref _frameIndex, value); }
        public string RectangleOverlayLabelText
        {
            get
            {
                if (_rectangleData is null) return string.Empty;
                if (!IsSelected) return string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleOverlayAverageFormat"), RectangleAverageText);
                double width = RectangleWidth * (HasPixelSpacing ? PixelSpacingX!.Value : 1);
                double height = RectangleHeight * (HasPixelSpacing ? PixelSpacingY!.Value : 1);
                string unit = HasPixelSpacing ? "mm" : "px";
                return HasRectangleStatistics
                    ? string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleOverlaySelectedFormat"), width, height, unit, RectangleOrientationDegrees!.Value, RectangleAverageText, RectanglePixelCount)
                    : string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleOverlaySelectedUnavailableFormat"), width, height, unit, RectangleOrientationDegrees!.Value, GetLocalizedResource("Measurement_RectangleStatisticsUnavailable"));
            }
        }
        public string RectangleSummaryText => _rectangleData is null ? string.Empty : $"{RectangleDimensionsText}{Environment.NewLine}{(HasRectangleStatistics ? string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleAverageSummaryFormat"), RectangleAverageText) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable"))}";
        public DateTime? ModifiedAt { get => _modifiedAtUtc; private set => SetProperty(ref _modifiedAtUtc, value); }
        public DateTime? ModifiedAtUtc => ModifiedAt;
        public MeasurementType MeasurementType { get; }
        public double? PixelSpacingX { get => _pixelSpacingX; private set { if (SetProperty(ref _pixelSpacingX, value)) { RaiseMeasurementAndPreviewPropertiesChanged(); RaiseRectangleDisplayPropertiesChanged(); } } }
        public double? PixelSpacingY { get => _pixelSpacingY; private set { if (SetProperty(ref _pixelSpacingY, value)) { RaiseMeasurementAndPreviewPropertiesChanged(); RaiseRectangleDisplayPropertiesChanged(); } } }
        public double Point1ImageX => _point1ImageX;
        public double Point1ImageY => _point1ImageY;
        public double? Point2ImageX { get => _point2ImageX; private set { if (SetProperty(ref _point2ImageX, value)) RaiseMeasurementAndPreviewPropertiesChanged(); } }
        public double? Point2ImageY { get => _point2ImageY; private set { if (SetProperty(ref _point2ImageY, value)) RaiseMeasurementAndPreviewPropertiesChanged(); } }
        public double? PreviewInnerAngleDegrees => MeasurementType == MeasurementType.Angle && VertexImageX.HasValue && VertexImageY.HasValue && HasPreviewPoint && TryCalculateAngle(Point1ImageX, Point1ImageY, VertexImageX.Value, VertexImageY.Value, PreviewPointImageX!.Value, PreviewPointImageY!.Value, PixelSpacingX, PixelSpacingY, out var angle) ? angle : null;
        public double? PreviewReflexAngleDegrees => PreviewInnerAngleDegrees is double innerAngle ? 360.0 - innerAngle : null;
        public double? PreviewAngleDegrees => AngleMode == AngleMeasurementMode.Reflex ? PreviewReflexAngleDegrees : PreviewInnerAngleDegrees;
        public double? PreviewDistanceMillimeters => MeasurementType == MeasurementType.Length && HasPreviewPoint && HasPixelSpacing ? CalculateDistance(Point1ImageX, Point1ImageY, PreviewPointImageX!.Value, PreviewPointImageY!.Value, PixelSpacingX!.Value, PixelSpacingY!.Value) : null;
        public double? PreviewDistancePixels => MeasurementType == MeasurementType.Length && HasPreviewPoint ? CalculateDistance(Point1ImageX, Point1ImageY, PreviewPointImageX!.Value, PreviewPointImageY!.Value, 1, 1) : null;
        public double? PreviewEndImageX => PreviewPointImageX;
        public double? PreviewEndImageY => PreviewPointImageY;
        public double? PreviewPointImageX { get => _previewPointImageX; private set { if (SetProperty(ref _previewPointImageX, value)) RaisePreviewPropertiesChanged(); } }
        public double? PreviewPointImageY { get => _previewPointImageY; private set { if (SetProperty(ref _previewPointImageY, value)) RaisePreviewPropertiesChanged(); } }
        public string PreviewLabelText => MeasurementType == MeasurementType.Angle ? PreviewAngleDegrees.HasValue ? string.Format(Resources.Measurement_LabelAngleFormat, PreviewAngleDegrees.Value) : string.Empty : PreviewDistanceMillimeters.HasValue ? string.Format(Resources.Measurement_LabelMillimeterFormat, PreviewDistanceMillimeters.Value) : PreviewDistancePixels.HasValue ? string.Format(Resources.Measurement_LabelPixelFormat, PreviewDistancePixels.Value) : string.Empty;
        /// <summary>
        /// Gets a validated snapshot of the rectangle's canonical image-coordinate geometry.
        /// </summary>
        public RectangleMeasurementData? RectangleData => _rectangleData?.CreateValidatedCopy();
        public double StartImageX => Point1ImageX;
        public double StartImageY => Point1ImageY;
        public double? VertexImageX { get => _vertexImageX; private set { if (SetProperty(ref _vertexImageX, value)) RaiseMeasurementAndPreviewPropertiesChanged(); } }
        public double? VertexImageY { get => _vertexImageY; private set { if (SetProperty(ref _vertexImageY, value)) RaiseMeasurementAndPreviewPropertiesChanged(); } }
        public string? Title { get => _title; set { if (SetProperty(ref _title, value)) { Touch(); RaisePropertyChanged(nameof(DisplayTitle)); } } }

        public static ViewportMeasurementViewModel CreateNewAngle(Point2D point1) => new(Guid.NewGuid(), MeasurementType.Angle, point1, DateTime.UtcNow, null);
        public static ViewportMeasurementViewModel CreateNewLength(Point2D point1) => new(Guid.NewGuid(), MeasurementType.Length, point1, DateTime.UtcNow, null);

        /// <summary>
        /// Creates an incomplete Rectangle draft whose geometry is not persistable until a second point is confirmed.
        /// </summary>
        public static ViewportMeasurementViewModel CreateNewRectangleDraft(Point2D point1) => new(Guid.NewGuid(), MeasurementType.Rectangle, point1, DateTime.UtcNow, null);

        /// <summary>
        /// Creates a complete axis-aligned rectangle from two finite image-coordinate points.
        /// </summary>
        public static ViewportMeasurementViewModel CreateNewRectangle(Point2D point1, Point2D point2)
        {
            ValidatePoint(point1, nameof(point1));
            ValidatePoint(point2, nameof(point2));
            if (!TryCreateRectangleData(point1, point2, out RectangleMeasurementData? data)) throw new ArgumentException("Rectangle points must define positive finite width and height.", nameof(point2));
            var measurement = new ViewportMeasurementViewModel(Guid.NewGuid(), MeasurementType.Rectangle, data!.Center, DateTime.UtcNow, null)
            {
                _rectangleData = data
            };
            return measurement;
        }

        internal static bool CanCreateRectangle(Point2D point1, Point2D point2) => point1 is not null && point2 is not null && double.IsFinite(point1.X) && double.IsFinite(point1.Y) && double.IsFinite(point2.X) && double.IsFinite(point2.Y) && TryCreateRectangleData(point1, point2, out _);

        internal bool TryGetPreviewRectangleData(out RectangleMeasurementData? data)
        {
            data = null;
            if (MeasurementType != MeasurementType.Rectangle || !HasPreviewPoint) return false;
            return TryCreateRectangleData(new Point2D { X = Point1ImageX, Y = Point1ImageY }, new Point2D { X = PreviewPointImageX!.Value, Y = PreviewPointImageY!.Value }, out data);
        }

        /// <summary>
        /// Creates a loaded rectangle while preserving its persisted identity and metadata.
        /// </summary>
        public static ViewportMeasurementViewModel CreateLoadedRectangle(Guid entityId, RectangleMeasurementData data, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc)
        {
            ArgumentNullException.ThrowIfNull(data);
            var measurement = new ViewportMeasurementViewModel(entityId, MeasurementType.Rectangle, data.Center, createdAtUtc, modifiedAtUtc)
            {
                _rectangleData = data.CreateValidatedCopy(),
                _title = title,
                _description = description
            };
            return measurement;
        }

        public static ViewportMeasurementViewModel CreateLoadedAngle(Guid entityId, Point2D point1, Point2D vertex, Point2D point2, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc, AngleMeasurementMode angleMode = AngleMeasurementMode.Inner)
        {
            var measurement = new ViewportMeasurementViewModel(entityId, MeasurementType.Angle, point1, createdAtUtc, modifiedAtUtc, angleMode);
            measurement.SetPixelSpacing(null, null);
            measurement.SetVertex(vertex);
            measurement.Complete(point2.X, point2.Y);
            measurement._title = title;
            measurement._description = description;
            measurement._modifiedAtUtc = modifiedAtUtc.HasValue ? NormalizeUtc(modifiedAtUtc.Value) : null;
            return measurement;
        }

        public static ViewportMeasurementViewModel CreateLoadedLength(Guid entityId, Point2D point1, Point2D point2, double? pixelSpacingX, double? pixelSpacingY, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc)
        {
            var measurement = new ViewportMeasurementViewModel(entityId, MeasurementType.Length, point1, createdAtUtc, modifiedAtUtc)
            {
                _point2ImageX = ValidateCoordinate(point2.X, nameof(point2)),
                _point2ImageY = ValidateCoordinate(point2.Y, nameof(point2)),
                _pixelSpacingX = pixelSpacingX,
                _pixelSpacingY = pixelSpacingY,
                _title = title,
                _description = description
            };
            return measurement;
        }

        internal static ViewportMeasurementViewModel CreateLoaded(Guid entityId, MeasurementType measurementType, MeasurementData data, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc) => (measurementType, data) switch
        {
            (MeasurementType.Length, LengthMeasurementData length) => CreateLoadedLength(entityId, length.StartPoint, length.EndPoint, null, null, title, description, createdAtUtc, modifiedAtUtc),
            (MeasurementType.Angle, AngleMeasurementData angle) => CreateLoadedAngle(entityId, angle.Point1, angle.Vertex, angle.Point2, title, description, createdAtUtc, modifiedAtUtc, angle.AngleMode),
            (MeasurementType.Rectangle, RectangleMeasurementData rectangle) => CreateLoadedRectangle(entityId, rectangle, title, description, createdAtUtc, modifiedAtUtc),
            _ => throw new NotSupportedException($"Measurement type '{measurementType}' does not match a supported measurement data type.")
        };

        public void Complete(double imageX, double imageY)
        {
            ValidateCoordinates(imageX, imageY);
            if (MeasurementType == MeasurementType.Rectangle)
            {
                if (!TryCreateRectangleData(new Point2D { X = Point1ImageX, Y = Point1ImageY }, new Point2D { X = imageX, Y = imageY }, out RectangleMeasurementData? rectangleData)) throw new InvalidOperationException("Rectangle points must define positive finite width and height.");
                PreviewPointImageX = null;
                PreviewPointImageY = null;
                SetRectangleGeometry(rectangleData!);
                return;
            }
            if (MeasurementType == MeasurementType.Angle && (!VertexImageX.HasValue || !VertexImageY.HasValue || (imageX == VertexImageX.Value && imageY == VertexImageY.Value) || (Point1ImageX == VertexImageX.Value && Point1ImageY == VertexImageY.Value))) throw new InvalidOperationException("An angle requires two non-zero arms from its vertex.");
            Point2ImageX = imageX;
            Point2ImageY = imageY;
            PreviewPointImageX = null;
            PreviewPointImageY = null;
            if (!IsComplete) throw new InvalidOperationException("The measurement points do not form a valid measurement.");
            Touch();
        }

        public ImagingMeasurementChangeData ToChangeData()
        {
            if (!IsComplete) throw new InvalidOperationException($"Measurement '{Id}' is not complete.");
            MeasurementData data = MeasurementType switch
            {
                MeasurementType.Length => new LengthMeasurementData { StartPoint = CreatePoint(Point1ImageX, Point1ImageY), EndPoint = CreatePoint(Point2ImageX!.Value, Point2ImageY!.Value) },
                MeasurementType.Angle => new AngleMeasurementData { Point1 = CreatePoint(Point1ImageX, Point1ImageY), Vertex = CreatePoint(VertexImageX!.Value, VertexImageY!.Value), Point2 = CreatePoint(Point2ImageX!.Value, Point2ImageY!.Value), AngleMode = AngleMode },
                MeasurementType.Rectangle => _rectangleData ?? throw new InvalidOperationException($"Rectangle measurement '{Id}' has no geometry."),
                _ => throw new InvalidOperationException($"Measurement type '{MeasurementType}' is not supported.")
            };
            return new ImagingMeasurementChangeData(MeasurementType, data, Title, Description);
        }

        public void SetPixelSpacing(double? pixelSpacingX, double? pixelSpacingY)
        {
            PixelSpacingX = pixelSpacingX;
            PixelSpacingY = pixelSpacingY;
        }

        public void SetDicomFrameContext(DicomImageFrame? frame)
        {
            SetPixelSpacing(frame?.PixelSpacingX, frame?.PixelSpacingY);
            FrameIndex = frame?.FrameIndex;
        }

        public void SetPreviewEndPoint(double imageX, double imageY) => SetPreviewPoint(imageX, imageY);

        /// <summary>
        /// Replaces rectangle geometry atomically after validating and normalizing the complete value.
        /// </summary>
        public void SetRectangleGeometry(RectangleMeasurementData geometry)
        {
            ArgumentNullException.ThrowIfNull(geometry);
            if (MeasurementType != MeasurementType.Rectangle) throw new InvalidOperationException("Only rectangle measurements have rectangle geometry.");
            RectangleMeasurementData normalizedGeometry = geometry.CreateValidatedCopy();
            if (_rectangleData is not null && HasSameGeometry(_rectangleData, normalizedGeometry)) return;
            _rectangleData = normalizedGeometry;
            RaiseRectangleGeometryChanged();
            Touch();
        }

        internal void BeginRectangleEdit()
        {
            if (MeasurementType != MeasurementType.Rectangle || !IsComplete || _rectangleData is null) throw new InvalidOperationException("Only a complete rectangle can be edited.");
            if (_isRectangleEditing) throw new InvalidOperationException("A rectangle edit is already active.");
            _rectangleEditSnapshot = _rectangleData.CreateValidatedCopy();
            _isRectangleEditing = true;
            RaisePropertyChanged(nameof(IsRectangleEditing));
        }

        internal void UpdateRectangleEdit(RectangleMeasurementData geometry)
        {
            if (!_isRectangleEditing) throw new InvalidOperationException("A rectangle edit is not active.");
            RectangleMeasurementData normalized = geometry.CreateValidatedCopy();
            if (_rectangleData is not null && HasSameGeometry(_rectangleData, normalized)) return;
            _rectangleData = normalized;
            RaiseRectangleGeometryChanged();
        }

        internal bool CompleteRectangleEdit()
        {
            if (!_isRectangleEditing || _rectangleEditSnapshot is null) return false;
            RectangleMeasurementData before = _rectangleEditSnapshot;
            bool changed = _rectangleData is not null && !HasSameGeometry(before, _rectangleData);
            _rectangleEditSnapshot = null;
            _isRectangleEditing = false;
            RaisePropertyChanged(nameof(IsRectangleEditing));
            if (changed) { Touch(); RaisePropertyChanged(nameof(RectangleData)); }
            return changed;
        }

        internal void CancelRectangleEdit()
        {
            if (!_isRectangleEditing || _rectangleEditSnapshot is null) return;
            _rectangleData = _rectangleEditSnapshot;
            RaiseRectangleGeometryChanged();
            _rectangleEditSnapshot = null;
            _isRectangleEditing = false;
            RaisePropertyChanged(nameof(IsRectangleEditing));
        }

        internal void RefreshRectangleStatistics(DicomImageFrame? frame)
        {
            if (MeasurementType != MeasurementType.Rectangle) return;
            _rectangleStatistics = RectangleRoiStatisticsCalculator.Calculate(frame, _rectangleData);
            _rectangleStatisticsIsCt = string.Equals(frame?.Modality, "CT", StringComparison.OrdinalIgnoreCase);
            RaiseRectangleStatisticsChanged();
        }

        public void SetPreviewPoint(double imageX, double imageY)
        {
            ValidateCoordinates(imageX, imageY);
            PreviewPointImageX = imageX;
            PreviewPointImageY = imageY;
        }

        public void SetVertex(Point2D vertex)
        {
            ArgumentNullException.ThrowIfNull(vertex);
            if (MeasurementType != MeasurementType.Angle || Point2ImageX.HasValue) throw new InvalidOperationException("Only an incomplete angle measurement can accept a vertex.");
            ValidatePoint(vertex, nameof(vertex));
            PreviewPointImageX = null;
            PreviewPointImageY = null;
            VertexImageX = vertex.X;
            VertexImageY = vertex.Y;
        }

        private static bool TryCreateRectangleData(Point2D point1, Point2D point2, out RectangleMeasurementData? data)
        {
            data = null;
            double width = Math.Abs(point2.X - point1.X);
            double height = Math.Abs(point2.Y - point1.Y);
            if (!double.IsFinite(width) || width <= 0 || !double.IsFinite(height) || height <= 0) return false;
            data = new RectangleMeasurementData
            {
                Center = new Point2D { X = point1.X / 2.0 + point2.X / 2.0, Y = point1.Y / 2.0 + point2.Y / 2.0 },
                Width = width,
                Height = height,
                RotationDegrees = 0
            }.CreateValidatedCopy();
            return true;
        }

        private static double? CalculateDistance(double x1, double y1, double x2, double y2, double spacingX, double spacingY)
        {
            var dx = (x2 - x1) * spacingX;
            var dy = (y2 - y1) * spacingY;
            var distance = Math.Sqrt(dx * dx + dy * dy);
            return double.IsFinite(distance) ? distance : null;
        }

        private static Point2D CreatePoint(double x, double y) => new() { X = x, Y = y };

        internal static bool HasSameGeometry(RectangleMeasurementData first, RectangleMeasurementData second) => first.Center.X.Equals(second.Center.X) && first.Center.Y.Equals(second.Center.Y) && first.Width.Equals(second.Width) && first.Height.Equals(second.Height) && first.RotationDegrees.Equals(second.RotationDegrees);

        private string FormatStatistic(double value) => string.Format(CultureInfo.CurrentCulture, GetLocalizedResource("Measurement_RectangleStatisticValueFormat"), value, _rectangleStatisticsIsCt ? GetLocalizedResource("Measurement_UnitHu") : string.Empty).TrimEnd();
        private static string GetLocalizedResource(string key) => Resources.ResourceManager.GetString(key, CultureInfo.CurrentUICulture) ?? throw new InvalidOperationException($"The imaging resource '{key}' is missing.");

        private void RaiseRectangleGeometryChanged()
        {
            RaisePropertyChanged(nameof(RectangleData)); RaisePropertyChanged(nameof(RectangleWidth)); RaisePropertyChanged(nameof(RectangleHeight)); RaisePropertyChanged(nameof(RectangleWidthText)); RaisePropertyChanged(nameof(RectangleHeightText)); RaisePropertyChanged(nameof(RectangleOrientationDegrees)); RaisePropertyChanged(nameof(RectangleOrientationText)); RaisePropertyChanged(nameof(RectangleDimensionsText)); RaisePropertyChanged(nameof(RectangleCenterImageX)); RaisePropertyChanged(nameof(RectangleCenterImageY)); RaisePropertyChanged(nameof(RectangleImagePositionXText)); RaisePropertyChanged(nameof(RectangleImagePositionYText)); RaisePropertyChanged(nameof(RectangleOverlayLabelText)); RaisePropertyChanged(nameof(RectangleSummaryText)); RaisePropertyChanged(nameof(LabelText)); RaisePropertyChanged(nameof(DisplayTitle));
        }

        private void RaiseRectangleStatisticsChanged()
        {
            RaisePropertyChanged(nameof(RectanglePixelCount)); RaisePropertyChanged(nameof(RectangleMinimum)); RaisePropertyChanged(nameof(RectangleMaximum)); RaisePropertyChanged(nameof(RectangleAverage)); RaisePropertyChanged(nameof(HasRectangleStatistics)); RaisePropertyChanged(nameof(RectangleMinimumText)); RaisePropertyChanged(nameof(RectangleMaximumText)); RaisePropertyChanged(nameof(RectangleAverageText)); RaisePropertyChanged(nameof(RectangleStatisticsDetailsText)); RaisePropertyChanged(nameof(RectangleOverlayLabelText)); RaisePropertyChanged(nameof(RectangleSummaryText)); RaisePropertyChanged(nameof(LabelText));
        }

        private void RaiseRectangleDisplayPropertiesChanged()
        {
            if (MeasurementType != MeasurementType.Rectangle) return;
            RaisePropertyChanged(nameof(RectangleWidthText)); RaisePropertyChanged(nameof(RectangleHeightText)); RaisePropertyChanged(nameof(RectangleDimensionsText)); RaisePropertyChanged(nameof(RectangleOverlayLabelText)); RaisePropertyChanged(nameof(RectangleSummaryText)); RaisePropertyChanged(nameof(LabelText)); RaisePropertyChanged(nameof(DisplayTitle));
        }

        private static double? CalculateAngle(double point1X, double point1Y, double vertexX, double vertexY, double point2X, double point2Y, double? spacingX, double? spacingY) => TryCalculateAngle(point1X, point1Y, vertexX, vertexY, point2X, point2Y, spacingX, spacingY, out var angle) ? angle : null;

        private static bool TryCalculateAngle(double point1X, double point1Y, double vertexX, double vertexY, double point2X, double point2Y, double? spacingX, double? spacingY, out double angle)
        {
            angle = default;
            // Lengths use physical axis spacing, so angle vectors must use the same scaling for anisotropic pixels.
            var scaleX = spacingX is > 0 && double.IsFinite(spacingX.Value) && spacingY is > 0 && double.IsFinite(spacingY.Value) ? spacingX.Value : 1.0;
            var scaleY = spacingX is > 0 && double.IsFinite(spacingX.Value) && spacingY is > 0 && double.IsFinite(spacingY.Value) ? spacingY.Value : 1.0;
            var x1 = (point1X - vertexX) * scaleX;
            var y1 = (point1Y - vertexY) * scaleY;
            var x2 = (point2X - vertexX) * scaleX;
            var y2 = (point2Y - vertexY) * scaleY;
            if (!double.IsFinite(x1) || !double.IsFinite(y1) || !double.IsFinite(x2) || !double.IsFinite(y2)) return false;
            var magnitude1 = Math.Max(Math.Abs(x1), Math.Abs(y1));
            var magnitude2 = Math.Max(Math.Abs(x2), Math.Abs(y2));
            if (magnitude1 == 0 || magnitude2 == 0) return false;
            x1 /= magnitude1; y1 /= magnitude1; x2 /= magnitude2; y2 /= magnitude2;
            var denominator = Math.Sqrt(x1 * x1 + y1 * y1) * Math.Sqrt(x2 * x2 + y2 * y2);
            if (!double.IsFinite(denominator) || denominator == 0) return false;
            var cosine = Math.Clamp((x1 * x2 + y1 * y2) / denominator, -1.0, 1.0);
            angle = Math.Acos(cosine) * (180.0 / Math.PI);
            return double.IsFinite(angle) && angle is >= 0.0 and <= 180.0;
        }

        private void RaiseAngleModePropertiesChanged()
        {
            RaisePropertyChanged(nameof(InnerAngleDegrees));
            RaisePropertyChanged(nameof(ReflexAngleDegrees));
            RaisePropertyChanged(nameof(AngleDegrees));
            RaisePropertyChanged(nameof(IsInnerAngle));
            RaisePropertyChanged(nameof(IsReflexAngle));
            RaisePropertyChanged(nameof(LabelText));
            RaisePropertyChanged(nameof(PreviewInnerAngleDegrees));
            RaisePropertyChanged(nameof(PreviewReflexAngleDegrees));
            RaisePropertyChanged(nameof(PreviewAngleDegrees));
            RaisePropertyChanged(nameof(PreviewLabelText));
        }

        private void RaiseMeasurementAndPreviewPropertiesChanged()
        {
            RaiseMeasurementPropertiesChanged();
            RaisePreviewPropertiesChanged();
        }

        private void RaiseMeasurementPropertiesChanged()
        {
            RaisePropertyChanged(nameof(IsComplete));
            RaisePropertyChanged(nameof(IsDraft));
            RaisePropertyChanged(nameof(DistancePixels));
            RaisePropertyChanged(nameof(DistanceMillimeters));
            RaisePropertyChanged(nameof(InnerAngleDegrees));
            RaisePropertyChanged(nameof(ReflexAngleDegrees));
            RaisePropertyChanged(nameof(AngleDegrees));
            RaisePropertyChanged(nameof(IsInnerAngle));
            RaisePropertyChanged(nameof(IsReflexAngle));
            RaisePropertyChanged(nameof(LabelText));
            RaisePropertyChanged(nameof(DisplayTitle));
            RaisePropertyChanged(nameof(Point2ImageX));
            RaisePropertyChanged(nameof(Point2ImageY));
            RaisePropertyChanged(nameof(EndImageX));
            RaisePropertyChanged(nameof(EndImageY));
        }

        private void RaisePreviewPropertiesChanged()
        {
            RaisePropertyChanged(nameof(HasPreviewEndPoint));
            RaisePropertyChanged(nameof(HasPreviewPoint));
            RaisePropertyChanged(nameof(PreviewDistancePixels));
            RaisePropertyChanged(nameof(PreviewDistanceMillimeters));
            RaisePropertyChanged(nameof(PreviewInnerAngleDegrees));
            RaisePropertyChanged(nameof(PreviewReflexAngleDegrees));
            RaisePropertyChanged(nameof(PreviewAngleDegrees));
            RaisePropertyChanged(nameof(PreviewLabelText));
            RaisePropertyChanged(nameof(PreviewPointImageX));
            RaisePropertyChanged(nameof(PreviewPointImageY));
            RaisePropertyChanged(nameof(PreviewEndImageX));
            RaisePropertyChanged(nameof(PreviewEndImageY));
        }

        private static DateTime NormalizeUtc(DateTime value) => value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
        private static double ValidateCoordinate(double value, string parameterName) => double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(parameterName, value, "Measurement coordinates must be finite.");
        private static void ValidateCoordinates(double x, double y) { ValidateCoordinate(x, nameof(x)); ValidateCoordinate(y, nameof(y)); }
        private static void ValidatePoint(Point2D point, string parameterName) { ArgumentNullException.ThrowIfNull(point, parameterName); ValidateCoordinates(point.X, point.Y); }
        private void Touch() => ModifiedAt = DateTime.UtcNow;
    }
}