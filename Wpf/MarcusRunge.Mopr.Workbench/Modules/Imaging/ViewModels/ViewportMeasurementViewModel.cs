using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Core.Mvvm;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System.Globalization;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed partial class ViewportMeasurementViewModel : ViewModelBase
    {
        private CultureInfo _displayCulture = CultureInfo.CurrentUICulture;
        private readonly DateTime _createdAtUtc;
        private readonly Guid _entityId;
        private readonly double _point1ImageX, _point1ImageY;
        private AngleMeasurementMode _angleMode = AngleMeasurementMode.Inner;
        private AnnotationMeasurementData? _annotationData;
        private string? _description, _title;
        private EllipseMeasurementData? _ellipseData, _ellipseEditSnapshot;
        private EllipseInteractionMode _ellipseEditMode;
        private EllipseRoiStatistics _ellipseStatistics;
        private bool _ellipseStatisticsIsCt, _isEllipseEditing;
        private int? _frameIndex;
        private bool _isSelected;
        private DateTime? _modifiedAtUtc;
        private PolygonMeasurementData? _polygonData, _polygonEditSnapshot;
        private bool _isPolygonEditing;
        private PolygonRoiStatistics _polygonStatistics;
        private readonly List<Point2D> _polygonDraftPoints = [];
        private RectangleMeasurementData? _rectangleData, _rectangleEditSnapshot;
        private RectangleInteractionMode _rectangleEditMode;
        private RectangleRoiStatistics _rectangleStatistics;
        private bool _rectangleStatisticsIsCt, _isRectangleEditing;
        private double? _vertexImageX, _vertexImageY, _point2ImageX, _point2ImageY, _pixelSpacingX, _pixelSpacingY, _previewPointImageX, _previewPointImageY;

        public ViewportMeasurementViewModel(double startImageX, double startImageY) : this(Guid.NewGuid(), MeasurementType.Length, new Point2D { X = startImageX, Y = startImageY }, DateTime.UtcNow, null)
        {
        }

        private ViewportMeasurementViewModel(Guid entityId, MeasurementType measurementType, Point2D point1, DateTime createdAtUtc, DateTime? modifiedAtUtc, AngleMeasurementMode angleMode = AngleMeasurementMode.Inner)
        {
            if (entityId == Guid.Empty) throw new ArgumentException("The measurement entity ID must not be empty.", nameof(entityId));
            ValidatePoint(point1, nameof(point1));
            if (measurementType is not (MeasurementType.Length or MeasurementType.Angle or MeasurementType.Ellipse or MeasurementType.Rectangle or MeasurementType.Polygon or MeasurementType.Freehand or MeasurementType.Annotation)) throw new ArgumentOutOfRangeException(nameof(measurementType), measurementType, "The measurement type is not supported by this view model.");
            if (angleMode is not (AngleMeasurementMode.Inner or AngleMeasurementMode.Reflex)) throw new ArgumentOutOfRangeException(nameof(angleMode), angleMode, "The angle mode is not supported.");
            _entityId = entityId;
            MeasurementType = measurementType;
            _point1ImageX = point1.X;
            _point1ImageY = point1.Y;
            _angleMode = angleMode;
            _createdAtUtc = NormalizeUtc(createdAtUtc);
            _modifiedAtUtc = modifiedAtUtc.HasValue ? NormalizeUtc(modifiedAtUtc.Value) : null;
        }

        /// <summary>Gets the measurement's angle in degrees, based on the current angle mode.</summary>
        public double? AngleDegrees => AngleMode == AngleMeasurementMode.Reflex ? ReflexAngleDegrees : InnerAngleDegrees;

        /// <summary>Gets or sets the angle measurement mode.</summary>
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

        /// <summary>Gets the measurement's creation timestamp in UTC.</summary>
        public DateTime CreatedAt => _createdAtUtc;

        /// <summary>Gets the measurement's creation timestamp in UTC.</summary>
        public DateTime CreatedAtUtc => _createdAtUtc;

        /// <summary>Gets or sets the measurement's description.</summary>
        public string? Description
        { get => _description; set { if (SetProperty(ref _description, value)) Touch(); } }

        /// <summary>Gets the measurement's display title, which is either the user-defined title or a default title based on the measurement type and values.</summary>
        public string DisplayTitle => MeasurementType == MeasurementType.Annotation ? GetAnnotationDisplayTitle() : !string.IsNullOrWhiteSpace(Title) ? Title : MeasurementType switch { MeasurementType.Angle => GetLocalizedResource(nameof(Resources.Measurement_AngleDefaultTitle)), MeasurementType.Rectangle => GetLocalizedResource("Measurement_RectangleDefaultTitle"), _ => DistanceMillimeters.HasValue ? string.Format(_displayCulture, GetLocalizedResource(nameof(Resources.Measurement_DefaultTitleMillimeterFormat)), DistanceMillimeters.Value) : DistancePixels.HasValue ? string.Format(_displayCulture, GetLocalizedResource(nameof(Resources.Measurement_DefaultTitlePixelFormat)), DistancePixels.Value) : GetLocalizedResource(nameof(Resources.Measurement_DefaultTitle)) };

        /// <summary>Gets or sets the measurement's title.</summary>
        public double? DistanceMillimeters => MeasurementType == MeasurementType.Length && IsComplete && HasPixelSpacing ? CalculateDistance(Point1ImageX, Point1ImageY, Point2ImageX!.Value, Point2ImageY!.Value, PixelSpacingX!.Value, PixelSpacingY!.Value) : null;

        /// <summary>Gets the measurement's distance in pixels, if applicable.</summary>
        public double? DistancePixels => MeasurementType == MeasurementType.Length && IsComplete ? CalculateDistance(Point1ImageX, Point1ImageY, Point2ImageX!.Value, Point2ImageY!.Value, 1, 1) : null;

        /// <summary>Gets the ellipse average pixel value, if available.</summary>
        public double? EllipseAverage => _ellipseStatistics.HasValues ? _ellipseStatistics.Average : null;

        public string EllipseAverageText => EllipseAverage.HasValue ? FormatEllipseStatistic(EllipseAverage.Value) : GetLocalizedResource("Measurement_EllipseStatisticsUnavailable");

        /// <summary>Gets a validated snapshot of the ellipse's canonical image-coordinate geometry.</summary>
        public EllipseMeasurementData? EllipseData => _ellipseData?.CreateValidatedCopy();

        /// <summary>Gets the ellipse major-axis length in the reported unit.</summary>
        public double EllipseMajorAxis => GetEllipseAxisMeasurements().MajorAxis;

        public string EllipseMajorAxisText => string.Format(_displayCulture, GetLocalizedResource("Measurement_EllipseAxisFormat"), EllipseMajorAxis, GetEllipseAxisUnitText());

        /// <summary>Gets the ellipse maximum pixel value, if available.</summary>
        public double? EllipseMaximum => _ellipseStatistics.HasValues ? _ellipseStatistics.Maximum : null;

        public string EllipseMaximumText => EllipseMaximum.HasValue ? FormatEllipseStatistic(EllipseMaximum.Value) : GetLocalizedResource("Measurement_EllipseStatisticsUnavailable");

        /// <summary>Gets the ellipse minimum pixel value, if available.</summary>
        public double? EllipseMinimum => _ellipseStatistics.HasValues ? _ellipseStatistics.Minimum : null;

        public string EllipseMinimumText => EllipseMinimum.HasValue ? FormatEllipseStatistic(EllipseMinimum.Value) : GetLocalizedResource("Measurement_EllipseStatisticsUnavailable");

        /// <summary>Gets the ellipse minor-axis length in the reported unit.</summary>
        public double EllipseMinorAxis => GetEllipseAxisMeasurements().MinorAxis;

        /// <summary>Gets the ellipse minor axis length in image coordinates.</summary>
        public string EllipseMinorAxisText => string.Format(_displayCulture, GetLocalizedResource("Measurement_EllipseAxisFormat"), EllipseMinorAxis, GetEllipseAxisUnitText());

        /// <summary>Gets the ellipse orientation in image coordinates.</summary>
        public double? EllipseOrientationDegrees => MeasurementType == MeasurementType.Ellipse ? _ellipseData?.RotationDegrees : null;

        public string EllipseOrientationText => _ellipseData is null ? string.Empty : string.Format(_displayCulture, GetLocalizedResource("Measurement_EllipseOrientationFormat"), _ellipseData.RotationDegrees);

        public string EllipseOverlayLabelText => _ellipseData is null ? string.Empty : IsSelected ? string.Format(_displayCulture, GetLocalizedResource("Measurement_EllipseOverlaySelectedFormat"), EllipseMajorAxis, EllipseMinorAxis, GetEllipseAxisUnitText(), EllipseOrientationDegrees ?? 0, EllipseAverageText, EllipsePixelCount) : string.Format(_displayCulture, GetLocalizedResource("Measurement_EllipseOverlayAverageFormat"), EllipseAverageText);

        /// <summary>Gets the ellipse pixel count.</summary>
        public int EllipsePixelCount => _ellipseStatistics.PixelCount;

        public string EllipseStatisticsDetailsText => HasEllipseStatistics ? string.Format(_displayCulture, GetLocalizedResource("Measurement_EllipseStatisticsDetailsFormat"), EllipsePixelCount, EllipseMinimumText, EllipseMaximumText, EllipseAverageText) : GetLocalizedResource("Measurement_EllipseStatisticsUnavailable");

        public string EllipseSummaryText => _ellipseData is null ? string.Empty : string.Format(_displayCulture, GetLocalizedResource("Measurement_EllipseSummaryFormat"), EllipseMajorAxisText, EllipseMinorAxisText, EllipseOrientationText, EllipseStatisticsDetailsText);

        /// <summary>Gets the measurement's end point's image X coordinate, if applicable.</summary>
        public double? EndImageX => MeasurementType == MeasurementType.Length ? Point2ImageX : null;

        /// <summary>Gets the measurement's end point's image Y coordinate, if applicable.</summary>
        public double? EndImageY => MeasurementType == MeasurementType.Length ? Point2ImageY : null;

        /// <summary>Gets the DICOM frame index associated with this measurement, if any.</summary>
        public int? FrameIndex { get => _frameIndex; private set => SetProperty(ref _frameIndex, value); }

        /// <summary>Gets whether ellipse pixel statistics are available.</summary>
        public bool HasEllipseStatistics => _ellipseStatistics.HasValues;

        /// <summary>Gets a value indicating whether the measurement has valid pixel spacing in both X and Y directions.</summary>
        public bool HasPixelSpacing => PixelSpacingX is > 0 && PixelSpacingY is > 0 && double.IsFinite(PixelSpacingX.Value) && double.IsFinite(PixelSpacingY.Value);

        /// <summary>Gets a value indicating whether the measurement has a preview point.</summary>
        public bool HasPreviewEndPoint => HasPreviewPoint;

        /// <summary>Gets a value indicating whether the measurement has a preview point.</summary>
        public bool HasPreviewPoint => PreviewPointImageX.HasValue && PreviewPointImageY.HasValue;

        /// <summary>Gets a value indicating whether the rectangle has statistics available.</summary>
        public bool HasRectangleStatistics => _rectangleStatistics.HasValues;

        /// <summary>Gets the measurement's unique identifier.</summary>
        public Guid Id => _entityId;

        /// <summary>Gets the measurement's inner angle in degrees, if applicable.</summary>
        public double? InnerAngleDegrees => MeasurementType == MeasurementType.Angle && IsComplete ? CalculateAngle(Point1ImageX, Point1ImageY, VertexImageX!.Value, VertexImageY!.Value, Point2ImageX!.Value, Point2ImageY!.Value, PixelSpacingX, PixelSpacingY) : null;

        /// <summary>Gets a value indicating whether the measurement is complete and valid.</summary>
        public bool IsComplete => MeasurementType switch
        {
            MeasurementType.Length => Point2ImageX.HasValue && Point2ImageY.HasValue,
            MeasurementType.Angle => VertexImageX.HasValue && VertexImageY.HasValue && Point2ImageX.HasValue && Point2ImageY.HasValue && TryCalculateAngle(Point1ImageX, Point1ImageY, VertexImageX.Value, VertexImageY.Value, Point2ImageX.Value, Point2ImageY.Value, PixelSpacingX, PixelSpacingY, out _),
            MeasurementType.Ellipse => _ellipseData is not null,
            MeasurementType.Rectangle => _rectangleData is not null,
            MeasurementType.Polygon => _polygonData is not null,
            MeasurementType.Freehand => _freehandData is not null,
            MeasurementType.Annotation => _annotationData is not null,
            _ => false
        };

        /// <summary>Gets a value indicating whether the measurement is a draft (incomplete).</summary>
        public bool IsDraft => !IsComplete;

        /// <summary>Gets a value indicating whether the rectangle is being edited.</summary>
        public bool IsEllipseEditing => _isEllipseEditing;

        /// <summary>Gets a value indicating whether the measurement is an inner angle.</summary>
        public bool IsInnerAngle => MeasurementType == MeasurementType.Angle && AngleMode == AngleMeasurementMode.Inner;

        public bool IsRectangleEditing => _isRectangleEditing;

        /// <summary>Gets a value indicating whether the measurement is a reflex angle.</summary>
        public bool IsReflexAngle => MeasurementType == MeasurementType.Angle && AngleMode == AngleMeasurementMode.Reflex;

        /// <summary>Gets or sets a value indicating whether the measurement is selected.</summary>
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (!SetProperty(ref _isSelected, value)) return;

                RaisePropertyChanged(nameof(EllipseOverlayLabelText));
                RaisePropertyChanged(nameof(RectangleOverlayLabelText));
            }
        }

        /// <summary>Gets the measurement's label text, which displays the angle or distance based on the measurement type.</summary>
        public string LabelText => MeasurementType == MeasurementType.Ellipse ? EllipseSummaryText : MeasurementType == MeasurementType.Rectangle ? RectangleSummaryText : MeasurementType == MeasurementType.Polygon ? PolygonSummaryText : MeasurementType == MeasurementType.Freehand ? FreehandSummaryText : MeasurementType == MeasurementType.Angle ? AngleDegrees.HasValue ? string.Format(_displayCulture, GetLocalizedResource(nameof(Resources.Measurement_LabelAngleFormat)), AngleDegrees.Value) : string.Empty : DistanceMillimeters.HasValue ? string.Format(_displayCulture, GetLocalizedResource(nameof(Resources.Measurement_LabelMillimeterFormat)), DistanceMillimeters.Value) : DistancePixels.HasValue ? string.Format(_displayCulture, GetLocalizedResource(nameof(Resources.Measurement_LabelPixelFormat)), DistancePixels.Value) : string.Empty;

        /// <summary>Gets the measurement type, which can be Length, Angle, or Rectangle.</summary>
        public MeasurementType MeasurementType { get; }

        /// <summary>Gets the last modified timestamp in UTC, if available.</summary>
        public DateTime? ModifiedAt { get => _modifiedAtUtc; private set => SetProperty(ref _modifiedAtUtc, value); }

        /// <summary>Gets the last modified timestamp in UTC, if available.</summary>
        public DateTime? ModifiedAtUtc => ModifiedAt;

        /// <summary>Gets the pixel spacing in the X direction, if available.</summary>
        public double? PixelSpacingX
        { get => _pixelSpacingX; private set { if (SetProperty(ref _pixelSpacingX, value)) { RaiseMeasurementAndPreviewPropertiesChanged(); RaiseRectangleDisplayPropertiesChanged(); } } }

        /// <summary>Gets the pixel spacing in the Y direction, if available.</summary>
        public double? PixelSpacingY
        { get => _pixelSpacingY; private set { if (SetProperty(ref _pixelSpacingY, value)) { RaiseMeasurementAndPreviewPropertiesChanged(); RaiseRectangleDisplayPropertiesChanged(); } } }

        /// <summary>Gets the first point's image X coordinate.</summary>
        public double Point1ImageX => _point1ImageX;

        /// <summary>Gets the first point's image Y coordinate.</summary>
        public double Point1ImageY => _point1ImageY;

        /// <summary>Gets the second point's image X coordinate, if available.</summary>
        public double? Point2ImageX
        { get => _point2ImageX; private set { if (SetProperty(ref _point2ImageX, value)) RaiseMeasurementAndPreviewPropertiesChanged(); } }

        /// <summary>Gets the second point's image Y coordinate, if available.</summary>
        public double? Point2ImageY
        { get => _point2ImageY; private set { if (SetProperty(ref _point2ImageY, value)) RaiseMeasurementAndPreviewPropertiesChanged(); } }

        /// <summary>Gets the preview angle in degrees, based on the current angle mode.</summary>
        public double? PreviewAngleDegrees => AngleMode == AngleMeasurementMode.Reflex ? PreviewReflexAngleDegrees : PreviewInnerAngleDegrees;

        /// <summary>Gets the preview distance in millimeters, if applicable.</summary>
        public double? PreviewDistanceMillimeters => MeasurementType == MeasurementType.Length && HasPreviewPoint && HasPixelSpacing ? CalculateDistance(Point1ImageX, Point1ImageY, PreviewPointImageX!.Value, PreviewPointImageY!.Value, PixelSpacingX!.Value, PixelSpacingY!.Value) : null;

        /// <summary>Gets the preview distance in pixels, if applicable.</summary>
        public double? PreviewDistancePixels => MeasurementType == MeasurementType.Length && HasPreviewPoint ? CalculateDistance(Point1ImageX, Point1ImageY, PreviewPointImageX!.Value, PreviewPointImageY!.Value, 1, 1) : null;

        /// <summary>Gets the preview end point's image X coordinate, if available.</summary>
        public double? PreviewEndImageX => PreviewPointImageX;

        /// <summary>Gets the preview end point's image Y coordinate, if available.</summary>
        public double? PreviewEndImageY => PreviewPointImageY;

        /// <summary>Gets the preview point's image X coordinate, if available.</summary>
        public double? PreviewInnerAngleDegrees => MeasurementType == MeasurementType.Angle && VertexImageX.HasValue && VertexImageY.HasValue && HasPreviewPoint && TryCalculateAngle(Point1ImageX, Point1ImageY, VertexImageX.Value, VertexImageY.Value, PreviewPointImageX!.Value, PreviewPointImageY!.Value, PixelSpacingX, PixelSpacingY, out var angle) ? angle : null;

        /// <summary>Gets the preview label text, which displays the preview angle or distance based on the measurement type.</summary>
        public string PreviewLabelText => MeasurementType == MeasurementType.Angle ? PreviewAngleDegrees.HasValue ? string.Format(GetLocalizedResource(nameof(Resources.Measurement_LabelAngleFormat)), PreviewAngleDegrees.Value) : string.Empty : PreviewDistanceMillimeters.HasValue ? string.Format(GetLocalizedResource(nameof(Resources.Measurement_LabelMillimeterFormat)), PreviewDistanceMillimeters.Value) : PreviewDistancePixels.HasValue ? string.Format(GetLocalizedResource(nameof(Resources.Measurement_LabelPixelFormat)), PreviewDistancePixels.Value) : string.Empty;

        /// <summary>Gets the preview point's image X coordinate, if available.</summary>
        public double? PreviewPointImageX
        { get => _previewPointImageX; private set { if (SetProperty(ref _previewPointImageX, value)) RaisePreviewPropertiesChanged(); } }

        /// <summary>Gets the preview point's image Y coordinate, if available.</summary>
        public double? PreviewPointImageY
        { get => _previewPointImageY; private set { if (SetProperty(ref _previewPointImageY, value)) RaisePreviewPropertiesChanged(); } }

        /// <summary>Gets the preview point's image Y coordinate, if available.</summary>
        public double? PreviewReflexAngleDegrees => PreviewInnerAngleDegrees is double innerAngle ? 360.0 - innerAngle : null;

        /// <summary>Gets the rectangle's average pixel value, if available.</summary>
        public double? RectangleAverage => _rectangleStatistics.HasValues ? _rectangleStatistics.Average : null;

        /// <summary>Gets the rectangle's average pixel value as a formatted string, if available.</summary>
        public string RectangleAverageText => RectangleAverage.HasValue ? FormatStatistic(RectangleAverage.Value) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable");

        /// <summary>Gets the rectangle center's image column, with the top-left pixel center at X = 0.</summary>
        public double? RectangleCenterImageX => _rectangleData?.Center.X;

        /// <summary>Gets the rectangle center's image row, with the top-left pixel center at Y = 0.</summary>
        public double? RectangleCenterImageY => _rectangleData?.Center.Y;

        /// <summary>
        /// Gets a validated snapshot of the rectangle's canonical image-coordinate geometry.
        /// </summary>
        public PolygonMeasurementData? PolygonData => _polygonData?.CreateValidatedCopy();

        public IReadOnlyList<Point2D> PolygonDraftPoints => [.. _polygonDraftPoints.Select(point => new Point2D { X = point.X, Y = point.Y })];
        public bool CanCompletePolygon => MeasurementType == MeasurementType.Polygon && _polygonDraftPoints.Count >= 3;
        public bool IsPolygonEditing => _isPolygonEditing;

        public double PolygonArea => _polygonStatistics.Area;
        public double PolygonPerimeter => _polygonStatistics.Perimeter;
        public int PolygonPixelCount => _polygonStatistics.PixelCount;
        public double? PolygonMinimum => _polygonStatistics.HasValues ? _polygonStatistics.Minimum : null;
        public double? PolygonMaximum => _polygonStatistics.HasValues ? _polygonStatistics.Maximum : null;
        public double? PolygonAverage => _polygonStatistics.HasValues ? _polygonStatistics.Average : null;
        public bool HasPolygonStatistics => _polygonStatistics.HasValues;
        public string PolygonAreaText => string.Format(_displayCulture, _polygonStatistics.Unit == PolygonMeasurementUnit.Millimeters ? "{0:F2} mm²" : "{0:F2} px²", PolygonArea);
        public string PolygonPerimeterText => string.Format(_displayCulture, _polygonStatistics.Unit == PolygonMeasurementUnit.Millimeters ? "{0:F2} mm" : "{0:F2} px", PolygonPerimeter);
        public string PolygonMinimumText => PolygonMinimum?.ToString("F2", _displayCulture) ?? "-";
        public string PolygonMaximumText => PolygonMaximum?.ToString("F2", _displayCulture) ?? "-";
        public string PolygonAverageText => PolygonAverage?.ToString("F2", _displayCulture) ?? "-";
        public string PolygonSummaryText => _polygonData is null ? string.Empty : $"{PolygonAreaText}, {PolygonPerimeterText}, n={PolygonPixelCount}, min={PolygonMinimumText}, max={PolygonMaximumText}, avg={PolygonAverageText}";

        public RectangleMeasurementData? RectangleData => _rectangleData?.CreateValidatedCopy();

        /// <summary>Gets the rectangle's dimensions and orientation as a formatted string, in either millimeters or pixels based on pixel spacing availability.</summary>
        public string RectangleDimensionsText => _rectangleData is null ? string.Empty : HasPixelSpacing ? string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleDimensionsMmFormat"), _rectangleData.Width * PixelSpacingX!.Value, _rectangleData.Height * PixelSpacingY!.Value, _rectangleData.RotationDegrees) : string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleDimensionsPxFormat"), _rectangleData.Width, _rectangleData.Height, _rectangleData.RotationDegrees);

        /// <summary>Gets the rectangle's height in pixels, if available.</summary>
        public double RectangleHeight => _rectangleData?.Height ?? 0;

        /// <summary>Gets the rectangle's height as a formatted string, in either millimeters or pixels based on pixel spacing availability.</summary>
        public string RectangleHeightText => _rectangleData is null ? string.Empty : HasPixelSpacing ? string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleDimensionMmFormat"), _rectangleData.Height * PixelSpacingY!.Value) : string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleDimensionPxFormat"), _rectangleData.Height);

        /// <summary>Gets the rectangle center's image position as a formatted string, with the top-left pixel center at (0,0).</summary>
        public string RectangleImagePositionXText => RectangleCenterImageX.HasValue ? string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleImagePositionFormat"), RectangleCenterImageX.Value) : string.Empty;

        /// <summary>Gets the rectangle center's image position as a formatted string, with the top-left pixel center at (0,0).</summary>
        public string RectangleImagePositionYText => RectangleCenterImageY.HasValue ? string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleImagePositionFormat"), RectangleCenterImageY.Value) : string.Empty;

        /// <summary>Gets the rectangle's maximum pixel value, if available.</summary>
        public double? RectangleMaximum => _rectangleStatistics.HasValues ? _rectangleStatistics.Maximum : null;

        /// <summary>Gets the rectangle's maximum pixel value as a formatted string, if available.</summary>
        public string RectangleMaximumText => RectangleMaximum.HasValue ? FormatStatistic(RectangleMaximum.Value) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable");

        /// <summary>Gets the rectangle's minimum pixel value, if available.</summary>
        public double? RectangleMinimum => _rectangleStatistics.HasValues ? _rectangleStatistics.Minimum : null;

        /// <summary>Gets the rectangle's minimum pixel value as a formatted string, if available.</summary>
        public string RectangleMinimumText => RectangleMinimum.HasValue ? FormatStatistic(RectangleMinimum.Value) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable");

        /// <summary>Gets the rectangle's orientation in degrees, if available.</summary>
        public double? RectangleOrientationDegrees => MeasurementType == MeasurementType.Rectangle ? _rectangleData?.RotationDegrees : null;

        /// <summary>Gets the rectangle's orientation as a formatted string, in degrees.</summary>
        public string RectangleOrientationText => _rectangleData is null ? string.Empty : string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleOrientationFormat"), _rectangleData.RotationDegrees);

        /// <summary>Gets a formatted string for the rectangle overlay label, which includes the rectangle's dimensions, orientation, center position, and average pixel value if available.</summary>
        public string RectangleOverlayLabelText
        {
            get
            {
                if (_rectangleData is null) return string.Empty;
                if (!IsSelected) return string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleOverlayAverageFormat"), RectangleAverageText);

                double width = RectangleWidth * (HasPixelSpacing ? PixelSpacingX!.Value : 1);
                double height = RectangleHeight * (HasPixelSpacing ? PixelSpacingY!.Value : 1);
                string unit = HasPixelSpacing ? "mm" : "px";
                double orientation = RectangleOrientationDegrees ?? 0.0;

                if (IsRectangleEditing)
                {
                    return RectangleEditMode switch
                    {
                        RectangleInteractionMode.Move => string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleOverlayEditingMoveFormat"), RectangleCenterImageX ?? 0.0, RectangleCenterImageY ?? 0.0),
                        RectangleInteractionMode.Resize => string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleOverlayEditingResizeFormat"), width, height, unit),
                        RectangleInteractionMode.Rotate => string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleOverlayEditingRotateFormat"), orientation),
                        _ => string.Empty
                    };
                }

                return HasRectangleStatistics
                    ? string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleOverlaySelectedFormat"), width, height, unit, orientation, RectangleAverageText, RectanglePixelCount)
                    : string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleOverlaySelectedUnavailableFormat"), width, height, unit, orientation, GetLocalizedResource("Measurement_RectangleStatisticsUnavailable"));
            }
        }

        /// <summary>Gets the rectangle's pixel count, if available.</summary>
        public int RectanglePixelCount => _rectangleStatistics.PixelCount;

        /// <summary>Gets the rectangle's statistics details as a formatted string, including pixel count, minimum, maximum, and average values if available.</summary>
        public string RectangleStatisticsDetailsText => HasRectangleStatistics ? string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleStatisticsDetailsFormat"), RectanglePixelCount, RectangleMinimumText, RectangleMaximumText, RectangleAverageText) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable");

        /// <summary>Gets a formatted string for the rectangle summary, which includes the rectangle's dimensions and average pixel value if available.</summary>
        public string RectangleSummaryText => _rectangleData is null ? string.Empty : $"{RectangleDimensionsText}{Environment.NewLine}{(HasRectangleStatistics ? string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleAverageSummaryFormat"), RectangleAverageText) : GetLocalizedResource("Measurement_RectangleStatisticsUnavailable"))}";

        /// <summary>Gets the rectangle's width in pixels, if available.</summary>
        public double RectangleWidth => _rectangleData?.Width ?? 0;

        /// <summary>Gets the rectangle's dimensions as a formatted string, in either millimeters or pixels based on pixel spacing availability.</summary>
        public string RectangleWidthText => _rectangleData is null ? string.Empty : HasPixelSpacing ? string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleDimensionMmFormat"), _rectangleData.Width * PixelSpacingX!.Value) : string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleDimensionPxFormat"), _rectangleData.Width);

        /// <summary>Gets the measurement's reflex angle in degrees, if applicable.</summary>
        public double? ReflexAngleDegrees => InnerAngleDegrees is double innerAngle ? 360.0 - innerAngle : null;

        /// <summary>
        /// Gets the starting point's image X coordinate.
        /// </summary>
        public double StartImageX => Point1ImageX;

        /// <summary>
        /// Gets the starting point's image Y coordinate.
        /// </summary>
        public double StartImageY => Point1ImageY;

        /// <summary>
        /// Gets or sets the measurement's title.
        /// </summary>
        public string? Title
        { get => _title; set { if (SetProperty(ref _title, value)) { Touch(); RaisePropertyChanged(nameof(DisplayTitle)); } } }

        /// <summary>
        /// Gets or sets the vertex point's image X coordinate.
        /// </summary>
        public double? VertexImageX
        { get => _vertexImageX; private set { if (SetProperty(ref _vertexImageX, value)) RaiseMeasurementAndPreviewPropertiesChanged(); } }

        /// <summary>
        /// Gets or sets the vertex point's image Y coordinate.
        /// </summary>
        public double? VertexImageY
        { get => _vertexImageY; private set { if (SetProperty(ref _vertexImageY, value)) RaiseMeasurementAndPreviewPropertiesChanged(); } }

        /// <summary>Gets the ellipse axis unit.</summary>
        internal EllipseAxisUnit EllipseAxisUnit => GetEllipseAxisMeasurements().Unit;

        /// <summary>Gets the active transient rectangle editing mode.</summary>
        internal EllipseInteractionMode EllipseEditMode => _ellipseEditMode;

        internal RectangleInteractionMode RectangleEditMode => _rectangleEditMode;

        /// <summary>Returns whether two image-coordinate points define a persistable ellipse.</summary>
        public static bool CanCreateEllipse(Point2D point1, Point2D point2) => TryCreateEllipseData(point1, point2, out _);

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

        /// <summary>
        /// Creates a loaded ellipse while preserving its persisted identity and metadata.
        /// </summary>
        public static ViewportMeasurementViewModel CreateLoadedEllipse(Guid entityId, EllipseMeasurementData data, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc)
        {
            ArgumentNullException.ThrowIfNull(data);
            var measurement = new ViewportMeasurementViewModel(entityId, MeasurementType.Ellipse, data.Center, createdAtUtc, modifiedAtUtc)
            {
                _ellipseData = data.CreateValidatedCopy(),
                _title = title,
                _description = description
            };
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

        /// <summary>
        /// Creates a new angle measurement.
        /// </summary>
        public static ViewportMeasurementViewModel CreateLoadedPolygon(Guid entityId, PolygonMeasurementData data, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc)
        {
            PolygonMeasurementData copy = data.CreateValidatedCopy();
            var measurement = new ViewportMeasurementViewModel(entityId, MeasurementType.Polygon, copy.Points[0], createdAtUtc, modifiedAtUtc) { _polygonData = copy, Title = title, Description = description };
            measurement._polygonDraftPoints.AddRange(copy.Points.Select(point => new Point2D { X = point.X, Y = point.Y }));
            return measurement;
        }

        public static ViewportMeasurementViewModel CreateNewAngle(Point2D point1) => new(Guid.NewGuid(), MeasurementType.Angle, point1, DateTime.UtcNow, null);

        /// <summary>
        /// Creates a complete axis-aligned ellipse from two finite image-coordinate points.
        /// </summary>
        public static ViewportMeasurementViewModel CreateNewEllipse(Point2D point1, Point2D point2)
        {
            ValidatePoint(point1, nameof(point1));
            ValidatePoint(point2, nameof(point2));
            if (!TryCreateEllipseData(point1, point2, out EllipseMeasurementData? data)) throw new ArgumentException("Ellipse points must define positive finite width and height.", nameof(point2));
            var measurement = new ViewportMeasurementViewModel(Guid.NewGuid(), MeasurementType.Ellipse, data!.Center, DateTime.UtcNow, null) { _ellipseData = data };
            return measurement;
        }

        /// <summary>Creates an incomplete ellipse draft whose geometry is not persistable until a second point is confirmed.</summary>
        public static ViewportMeasurementViewModel CreateNewEllipseDraft(Point2D point1) => new(Guid.NewGuid(), MeasurementType.Ellipse, point1, DateTime.UtcNow, null);

        /// <summary>
        /// Creates a new length measurement.
        /// </summary>
        public static ViewportMeasurementViewModel CreateNewLength(Point2D point1) => new(Guid.NewGuid(), MeasurementType.Length, point1, DateTime.UtcNow, null);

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

        /// <summary>
        /// Creates an incomplete Rectangle draft whose geometry is not persistable until a second point is confirmed.
        /// </summary>
        public static ViewportMeasurementViewModel CreateNewRectangleDraft(Point2D point1) => new(Guid.NewGuid(), MeasurementType.Rectangle, point1, DateTime.UtcNow, null);

        public static ViewportMeasurementViewModel CreateNewPolygonDraft(Point2D point1)
        {
            var measurement = new ViewportMeasurementViewModel(Guid.NewGuid(), MeasurementType.Polygon, point1, DateTime.UtcNow, null);
            measurement._polygonDraftPoints.Add(new Point2D { X = point1.X, Y = point1.Y });
            return measurement;
        }

        public void AddPolygonPoint(Point2D point)
        {
            if (MeasurementType != MeasurementType.Polygon || IsComplete) throw new InvalidOperationException("Only an incomplete polygon can accept vertices.");
            ValidatePoint(point, nameof(point));
            if (_polygonDraftPoints.Any(existing => existing.X == point.X && existing.Y == point.Y)) return;
            _polygonDraftPoints.Add(new Point2D { X = point.X, Y = point.Y });
            PreviewPointImageX = null;
            PreviewPointImageY = null;
            RaisePropertyChanged(nameof(PolygonDraftPoints));
            RaisePropertyChanged(nameof(CanCompletePolygon));
        }

        public bool CompletePolygon()
        {
            if (!CanCompletePolygon) return false;
            try { _polygonData = new PolygonMeasurementData { Points = [.. _polygonDraftPoints.Select(point => new Point2D { X = point.X, Y = point.Y })] }.CreateValidatedCopy(); }
            catch (ArgumentException) { return false; }
            PreviewPointImageX = null;
            PreviewPointImageY = null;
            RaisePropertyChanged(nameof(PolygonData));
            RaisePropertyChanged(nameof(IsComplete));
            return true;
        }

        public void Complete(double imageX, double imageY)
        {
            ValidateCoordinates(imageX, imageY);
            if (MeasurementType == MeasurementType.Ellipse)
            {
                if (!TryCreateEllipseData(new Point2D { X = Point1ImageX, Y = Point1ImageY }, new Point2D { X = imageX, Y = imageY }, out EllipseMeasurementData? ellipseData)) throw new InvalidOperationException("Ellipse points must define positive finite width and height.");
                PreviewPointImageX = null;
                PreviewPointImageY = null;
                _ellipseData = ellipseData;
                RaiseEllipseGeometryChanged();
                Touch();
                return;
            }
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

        public void SetDicomFrameContext(DicomImageFrame? frame)
        {
            // Patient coordinates are derived from the active frame and never become persisted measurement state.
            _patientCoordinateFrame = frame;
            SetPixelSpacing(frame?.PixelSpacingX, frame?.PixelSpacingY);
            FrameIndex = frame?.FrameIndex;
            if (MeasurementType == MeasurementType.Polygon)
            {
                _polygonStatistics = PolygonRoiStatisticsCalculator.Calculate(frame, _polygonData);
                RaisePolygonStatisticsChanged();
            }
            else if (MeasurementType == MeasurementType.Freehand)
            {
                RefreshFreehandStatistics(frame);
            }
        }

        public void SetPixelSpacing(double? pixelSpacingX, double? pixelSpacingY)
        {
            PixelSpacingX = pixelSpacingX;
            PixelSpacingY = pixelSpacingY;
        }

        public void SetPreviewEndPoint(double imageX, double imageY) => SetPreviewPoint(imageX, imageY);

        public void SetPreviewPoint(double imageX, double imageY)
        {
            ValidateCoordinates(imageX, imageY);
            PreviewPointImageX = imageX;
            PreviewPointImageY = imageY;
        }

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

        public ImagingMeasurementChangeData ToChangeData()
        {
            if (!IsComplete) throw new InvalidOperationException($"Measurement '{Id}' is not complete.");
            MeasurementData data = MeasurementType switch
            {
                MeasurementType.Length => new LengthMeasurementData { StartPoint = CreatePoint(Point1ImageX, Point1ImageY), EndPoint = CreatePoint(Point2ImageX!.Value, Point2ImageY!.Value) },
                MeasurementType.Angle => new AngleMeasurementData { Point1 = CreatePoint(Point1ImageX, Point1ImageY), Vertex = CreatePoint(VertexImageX!.Value, VertexImageY!.Value), Point2 = CreatePoint(Point2ImageX!.Value, Point2ImageY!.Value), AngleMode = AngleMode },
                MeasurementType.Ellipse => _ellipseData?.CreateValidatedCopy() ?? throw new InvalidOperationException($"Ellipse measurement '{Id}' has no geometry."),
                MeasurementType.Rectangle => _rectangleData?.CreateValidatedCopy() ?? throw new InvalidOperationException($"Rectangle measurement '{Id}' has no geometry."),
                MeasurementType.Polygon => _polygonData?.CreateValidatedCopy() ?? throw new InvalidOperationException($"Polygon measurement '{Id}' has no geometry."),
                MeasurementType.Freehand => _freehandData?.CreateValidatedCopy() ?? throw new InvalidOperationException($"Freehand measurement '{Id}' has no geometry."),
                MeasurementType.Annotation => _annotationData?.CreateValidatedCopy() ?? throw new InvalidOperationException($"Annotation measurement '{Id}' has no content."),
                _ => throw new InvalidOperationException($"Measurement type '{MeasurementType}' is not supported.")
            };
            return new ImagingMeasurementChangeData(MeasurementType, data, Title, Description);
        }

        internal static bool CanCreateRectangle(Point2D point1, Point2D point2) => point1 is not null && point2 is not null && double.IsFinite(point1.X) && double.IsFinite(point1.Y) && double.IsFinite(point2.X) && double.IsFinite(point2.Y) && TryCreateRectangleData(point1, point2, out _);

        internal static ViewportMeasurementViewModel CreateLoaded(Guid entityId, MeasurementType measurementType, MeasurementData data, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc) => (measurementType, data) switch
        {
            (MeasurementType.Length, LengthMeasurementData length) => CreateLoadedLength(entityId, length.StartPoint, length.EndPoint, null, null, title, description, createdAtUtc, modifiedAtUtc),
            (MeasurementType.Angle, AngleMeasurementData angle) => CreateLoadedAngle(entityId, angle.Point1, angle.Vertex, angle.Point2, title, description, createdAtUtc, modifiedAtUtc, angle.AngleMode),
            (MeasurementType.Ellipse, EllipseMeasurementData ellipse) => CreateLoadedEllipse(entityId, ellipse, title, description, createdAtUtc, modifiedAtUtc),
            (MeasurementType.Rectangle, RectangleMeasurementData rectangle) => CreateLoadedRectangle(entityId, rectangle, title, description, createdAtUtc, modifiedAtUtc),
            (MeasurementType.Polygon, PolygonMeasurementData polygon) => CreateLoadedPolygon(entityId, polygon, title, description, createdAtUtc, modifiedAtUtc),
            (MeasurementType.Freehand, FreehandMeasurementData freehand) => CreateLoadedFreehand(entityId, freehand, title, description, createdAtUtc, modifiedAtUtc),
            (MeasurementType.Annotation, AnnotationMeasurementData annotation) => CreateLoadedAnnotation(entityId, annotation, title, description, createdAtUtc, modifiedAtUtc),
            _ => throw new NotSupportedException($"Measurement type '{measurementType}' does not match a supported measurement data type.")
        };

        internal static bool HasSameGeometry(EllipseMeasurementData first, EllipseMeasurementData second) => first.Center.X.Equals(second.Center.X) && first.Center.Y.Equals(second.Center.Y) && first.Width.Equals(second.Width) && first.Height.Equals(second.Height) && first.RotationDegrees.Equals(second.RotationDegrees);

        internal static bool HasSameGeometry(RectangleMeasurementData first, RectangleMeasurementData second) => first.Center.X.Equals(second.Center.X) && first.Center.Y.Equals(second.Center.Y) && first.Width.Equals(second.Width) && first.Height.Equals(second.Height) && first.RotationDegrees.Equals(second.RotationDegrees);

        internal void BeginEllipseEdit() => BeginEllipseEdit(EllipseInteractionMode.Move);

        internal void BeginEllipseEdit(EllipseInteractionMode mode)
        {
            if (MeasurementType != MeasurementType.Ellipse || _ellipseData is null) throw new InvalidOperationException("Only a complete ellipse can be edited.");
            if (mode == EllipseInteractionMode.None) throw new ArgumentOutOfRangeException(nameof(mode), mode, "An ellipse edit requires an active interaction mode.");
            if (_isEllipseEditing) throw new InvalidOperationException("An ellipse edit is already active.");
            _ellipseEditSnapshot = _ellipseData.CreateValidatedCopy();
            _ellipseEditMode = mode;
            _isEllipseEditing = true;
            RaisePropertyChanged(nameof(IsEllipseEditing));
            RaisePropertyChanged(nameof(EllipseEditMode));
        }

        internal void BeginRectangleEdit() => BeginRectangleEdit(RectangleInteractionMode.Move);

        internal void BeginRectangleEdit(RectangleInteractionMode mode)
        {
            if (MeasurementType != MeasurementType.Rectangle || !IsComplete || _rectangleData is null) throw new InvalidOperationException("Only a complete rectangle can be edited.");
            if (mode == RectangleInteractionMode.None) throw new ArgumentOutOfRangeException(nameof(mode), mode, "A rectangle edit requires an active interaction mode.");
            if (_isRectangleEditing) throw new InvalidOperationException("A rectangle edit is already active.");
            _rectangleEditSnapshot = _rectangleData.CreateValidatedCopy();
            _rectangleEditMode = mode;
            _isRectangleEditing = true;
            RaisePropertyChanged(nameof(IsRectangleEditing));
            RaisePropertyChanged(nameof(RectangleEditMode));
            RaisePropertyChanged(nameof(RectangleOverlayLabelText));
        }

        internal void CancelEllipseEdit()
        {
            if (!_isEllipseEditing || _ellipseEditSnapshot is null) return;
            _ellipseData = _ellipseEditSnapshot;
            _ellipseEditSnapshot = null;
            _ellipseEditMode = EllipseInteractionMode.None;
            _isEllipseEditing = false;
            RaiseEllipseGeometryChanged();
            RaisePropertyChanged(nameof(IsEllipseEditing));
            RaisePropertyChanged(nameof(EllipseEditMode));
        }

        internal void BeginPolygonEdit()
        {
            if (MeasurementType != MeasurementType.Polygon || _polygonData is null || _isPolygonEditing) throw new InvalidOperationException("A completed polygon is required to begin editing.");
            _polygonEditSnapshot = _polygonData.CreateValidatedCopy();
            _isPolygonEditing = true;
            RaisePropertyChanged(nameof(IsPolygonEditing));
        }

        internal void UpdatePolygonEdit(PolygonMeasurementData geometry)
        {
            if (!_isPolygonEditing) throw new InvalidOperationException("A polygon edit is not active.");
            _polygonData = geometry.CreateValidatedCopy();
            RaisePropertyChanged(nameof(PolygonData));
        }

        internal void CancelPolygonEdit()
        {
            if (!_isPolygonEditing || _polygonEditSnapshot is null) return;
            _polygonData = _polygonEditSnapshot;
            _polygonEditSnapshot = null;
            _isPolygonEditing = false;
            RaisePropertyChanged(nameof(PolygonData));
            RaisePropertyChanged(nameof(IsPolygonEditing));
        }

        internal bool CompletePolygonEdit()
        {
            if (!_isPolygonEditing || _polygonEditSnapshot is null || _polygonData is null) return false;
            bool changed = !HasSamePolygonGeometry(_polygonEditSnapshot, _polygonData);
            _polygonEditSnapshot = null;
            _isPolygonEditing = false;
            RaisePropertyChanged(nameof(IsPolygonEditing));
            if (changed) { Touch(); RaisePropertyChanged(nameof(PolygonData)); RaisePolygonStatisticsChanged(); }
            return changed;
        }

        private static bool HasSamePolygonGeometry(PolygonMeasurementData first, PolygonMeasurementData second) => first.Points.Count == second.Points.Count && first.Points.Zip(second.Points, (left, right) => left.X == right.X && left.Y == right.Y).All(equal => equal);

        internal void CancelRectangleEdit()
        {
            if (!_isRectangleEditing || _rectangleEditSnapshot is null) return;
            _rectangleData = _rectangleEditSnapshot;
            RaiseRectangleGeometryChanged();
            _rectangleEditSnapshot = null;
            _rectangleEditMode = RectangleInteractionMode.None;
            _isRectangleEditing = false;
            RaisePropertyChanged(nameof(IsRectangleEditing));
            RaisePropertyChanged(nameof(RectangleEditMode));
            RaisePropertyChanged(nameof(RectangleOverlayLabelText));
        }

        internal bool CompleteEllipseEdit()
        {
            if (!_isEllipseEditing || _ellipseEditSnapshot is null) return false;
            EllipseMeasurementData before = _ellipseEditSnapshot;
            bool changed = _ellipseData is not null && !HasSameGeometry(before, _ellipseData);
            _ellipseEditSnapshot = null;
            _ellipseEditMode = EllipseInteractionMode.None;
            _isEllipseEditing = false;
            RaisePropertyChanged(nameof(IsEllipseEditing));
            RaisePropertyChanged(nameof(EllipseEditMode));
            if (changed) { Touch(); RaisePropertyChanged(nameof(EllipseData)); }
            return changed;
        }

        internal bool CompleteRectangleEdit()
        {
            if (!_isRectangleEditing || _rectangleEditSnapshot is null) return false;
            RectangleMeasurementData before = _rectangleEditSnapshot;
            bool changed = _rectangleData is not null && !HasSameGeometry(before, _rectangleData);
            _rectangleEditSnapshot = null;
            _rectangleEditMode = RectangleInteractionMode.None;
            _isRectangleEditing = false;
            RaisePropertyChanged(nameof(IsRectangleEditing));
            RaisePropertyChanged(nameof(RectangleEditMode));
            RaisePropertyChanged(nameof(RectangleOverlayLabelText));
            if (changed) { Touch(); RaisePropertyChanged(nameof(RectangleData)); }
            return changed;
        }

        internal void RefreshEllipseStatistics(DicomImageFrame? frame)
        {
            _ellipseStatistics = EllipseRoiStatisticsCalculator.Calculate(frame, _ellipseData);
            _ellipseStatisticsIsCt = string.Equals(frame?.Modality, "CT", StringComparison.OrdinalIgnoreCase);
            RaiseEllipseStatisticsChanged();
        }

        internal void RefreshRectangleStatistics(DicomImageFrame? frame)
        {
            if (MeasurementType != MeasurementType.Rectangle) return;
            _rectangleStatistics = RectangleRoiStatisticsCalculator.Calculate(frame, _rectangleData);
            _rectangleStatisticsIsCt = string.Equals(frame?.Modality, "CT", StringComparison.OrdinalIgnoreCase);
            RaiseRectangleStatisticsChanged();
        }

        internal bool TryGetPreviewRectangleData(out RectangleMeasurementData? data)
        {
            data = null;
            if (MeasurementType != MeasurementType.Rectangle || !HasPreviewPoint) return false;
            return TryCreateRectangleData(new Point2D { X = Point1ImageX, Y = Point1ImageY }, new Point2D { X = PreviewPointImageX!.Value, Y = PreviewPointImageY!.Value }, out data);
        }

        internal void UpdateEllipseEdit(EllipseMeasurementData geometry)
        {
            if (!_isEllipseEditing) throw new InvalidOperationException("An ellipse edit is not active.");

            EllipseMeasurementData normalized = geometry.CreateValidatedCopy();
            if (_ellipseData is not null && HasSameGeometry(_ellipseData, normalized)) return;

            _ellipseData = normalized;
            RaiseEllipseGeometryChanged();
        }

        internal void UpdateRectangleEdit(RectangleMeasurementData geometry)
        {
            if (!_isRectangleEditing) throw new InvalidOperationException("A rectangle edit is not active.");
            RectangleMeasurementData normalized = geometry.CreateValidatedCopy();
            if (_rectangleData is not null && HasSameGeometry(_rectangleData, normalized)) return;
            _rectangleData = normalized;
            RaiseRectangleGeometryChanged();
        }

        private static double? CalculateAngle(double point1X, double point1Y, double vertexX, double vertexY, double point2X, double point2Y, double? spacingX, double? spacingY) => TryCalculateAngle(point1X, point1Y, vertexX, vertexY, point2X, point2Y, spacingX, spacingY, out var angle) ? angle : null;

        private static double? CalculateDistance(double x1, double y1, double x2, double y2, double spacingX, double spacingY)
        {
            var dx = (x2 - x1) * spacingX;
            var dy = (y2 - y1) * spacingY;
            var distance = Math.Sqrt(dx * dx + dy * dy);
            return double.IsFinite(distance) ? distance : null;
        }

        private static Point2D CreatePoint(double x, double y) => new() { X = x, Y = y };

        internal void ApplyDisplayCulture(CultureInfo culture)
        {
            ArgumentNullException.ThrowIfNull(culture);
            if (_displayCulture.Name == culture.Name) return;
            _displayCulture = culture;
            // Only calculated presentation values change. No geometry, timestamp or session mutation.
            RaisePropertyChanged(nameof(AnnotationText));
            RaisePropertyChanged(nameof(DisplayTitle));
            RaisePropertyChanged(nameof(EllipseAverageText));
            RaisePropertyChanged(nameof(EllipseMajorAxisText));
            RaisePropertyChanged(nameof(EllipseMaximumText));
            RaisePropertyChanged(nameof(EllipseMinimumText));
            RaisePropertyChanged(nameof(EllipseMinorAxisText));
            RaisePropertyChanged(nameof(EllipseOrientationText));
            RaisePropertyChanged(nameof(EllipseOverlayLabelText));
            RaisePropertyChanged(nameof(EllipseStatisticsDetailsText));
            RaisePropertyChanged(nameof(EllipseSummaryText));
            RaisePropertyChanged(nameof(EquivalentCircularDiameterText));
            RaisePropertyChanged(nameof(FreehandAreaText));
            RaisePropertyChanged(nameof(FreehandAverageText));
            RaisePropertyChanged(nameof(FreehandMaximumText));
            RaisePropertyChanged(nameof(FreehandMinimumText));
            RaisePropertyChanged(nameof(FreehandPerimeterText));
            RaisePropertyChanged(nameof(FreehandSummaryText));
            RaisePropertyChanged(nameof(LabelText));
            RaisePropertyChanged(nameof(MaximumDiameterText));
            RaisePropertyChanged(nameof(MeanDiameterText));
            RaisePropertyChanged(nameof(MinimumDiameterText));
            RaisePropertyChanged(nameof(PolygonAreaText));
            RaisePropertyChanged(nameof(PolygonAverageText));
            RaisePropertyChanged(nameof(PolygonMaximumText));
            RaisePropertyChanged(nameof(PolygonMinimumText));
            RaisePropertyChanged(nameof(PolygonPerimeterText));
            RaisePropertyChanged(nameof(PolygonSummaryText));
            RaisePropertyChanged(nameof(PreviewLabelText));
            RaisePropertyChanged(nameof(RectangleAverageText));
            RaisePropertyChanged(nameof(RectangleDimensionsText));
            RaisePropertyChanged(nameof(RectangleHeightText));
            RaisePropertyChanged(nameof(RectangleImagePositionXText));
            RaisePropertyChanged(nameof(RectangleImagePositionYText));
            RaisePropertyChanged(nameof(RectangleMaximumText));
            RaisePropertyChanged(nameof(RectangleMinimumText));
            RaisePropertyChanged(nameof(RectangleOrientationText));
            RaisePropertyChanged(nameof(RectangleOverlayLabelText));
            RaisePropertyChanged(nameof(RectangleStatisticsDetailsText));
            RaisePropertyChanged(nameof(RectangleSummaryText));
            RaisePropertyChanged(nameof(RectangleWidthText));
        }

        private string GetLocalizedResource(string key) => Resources.ResourceManager.GetString(key, _displayCulture) ?? throw new InvalidOperationException($"The imaging resource '{key}' is missing.");

        private static DateTime NormalizeUtc(DateTime value) => value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();

        private static double Square(double value) => value * value;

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

        private static bool TryCreateEllipseData(Point2D point1, Point2D point2, out EllipseMeasurementData? data)
        {
            data = null;
            double width = Math.Abs(point2.X - point1.X), height = Math.Abs(point2.Y - point1.Y);
            if (!double.IsFinite(width) || width <= 0 || !double.IsFinite(height) || height <= 0) return false;
            data = new EllipseMeasurementData
            {
                Center = new Point2D { X = point1.X / 2.0 + point2.X / 2.0, Y = point1.Y / 2.0 + point2.Y / 2.0 },
                Width = width,
                Height = height,
                RotationDegrees = 0
            }.CreateValidatedCopy();
            return true;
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

        private static double ValidateCoordinate(double value, string parameterName) => double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(parameterName, value, "Measurement coordinates must be finite.");

        private static void ValidateCoordinates(double x, double y)
        { ValidateCoordinate(x, nameof(x)); ValidateCoordinate(y, nameof(y)); }

        private static void ValidatePoint(Point2D point, string parameterName)
        { ArgumentNullException.ThrowIfNull(point, parameterName); ValidateCoordinates(point.X, point.Y); }

        private string FormatEllipseStatistic(double value) => string.Format(_displayCulture, GetLocalizedResource("Measurement_EllipseStatisticValueFormat"), value, _ellipseStatisticsIsCt ? GetLocalizedResource("Measurement_UnitHu") : string.Empty).TrimEnd();

        private string FormatStatistic(double value) => string.Format(_displayCulture, GetLocalizedResource("Measurement_RectangleStatisticValueFormat"), value, _rectangleStatisticsIsCt ? GetLocalizedResource("Measurement_UnitHu") : string.Empty).TrimEnd();

        private EllipseAxisMeasurements GetEllipseAxisMeasurements()
        {
            if (_ellipseData is null) return default;

            if (!HasPixelSpacing)
            {
                return new EllipseAxisMeasurements(Math.Max(_ellipseData.Width, _ellipseData.Height), Math.Min(_ellipseData.Width, _ellipseData.Height), EllipseAxisUnit.Pixels);
            }

            double angle = _ellipseData.RotationDegrees * Math.PI / 180.0;
            double cosine = Math.Cos(angle), sine = Math.Sin(angle);
            double widthMillimeters = _ellipseData.Width * Math.Sqrt(Square(cosine * PixelSpacingX!.Value) + Square(sine * PixelSpacingY!.Value));
            double heightMillimeters = _ellipseData.Height * Math.Sqrt(Square(sine * PixelSpacingX.Value) + Square(cosine * PixelSpacingY.Value));

            return new EllipseAxisMeasurements(Math.Max(widthMillimeters, heightMillimeters), Math.Min(widthMillimeters, heightMillimeters), EllipseAxisUnit.Millimeters);
        }

        private readonly record struct EllipseAxisMeasurements(double MajorAxis, double MinorAxis, EllipseAxisUnit Unit);

        private string GetEllipseAxisUnitText() => _ellipseStatistics.AxisUnit == EllipseAxisUnit.Millimeters ? "mm" : "px";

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

        private void RaiseEllipseGeometryChanged()
        {
            RaisePropertyChanged(nameof(EllipseData));
            RaisePropertyChanged(nameof(EllipseMajorAxis));
            RaisePropertyChanged(nameof(EllipseMinorAxis));
            RaisePropertyChanged(nameof(EllipseAxisUnit));
            RaisePropertyChanged(nameof(EllipseMajorAxisText));
            RaisePropertyChanged(nameof(EllipseMinorAxisText));
            RaisePropertyChanged(nameof(EllipseOrientationDegrees));
            RaisePropertyChanged(nameof(EllipseOrientationText));
            RaisePropertyChanged(nameof(EllipseOverlayLabelText));
            RaisePropertyChanged(nameof(EllipseSummaryText));
            RaisePropertyChanged(nameof(LabelText));
            RaisePropertyChanged(nameof(DisplayTitle));
        }

        private void RaiseEllipseStatisticsChanged()
        {
            RaisePropertyChanged(nameof(EllipsePixelCount)); RaisePropertyChanged(nameof(EllipseMinimum)); RaisePropertyChanged(nameof(EllipseMaximum)); RaisePropertyChanged(nameof(EllipseAverage)); RaisePropertyChanged(nameof(HasEllipseStatistics)); RaisePropertyChanged(nameof(EllipseMajorAxis)); RaisePropertyChanged(nameof(EllipseMinorAxis)); RaisePropertyChanged(nameof(EllipseAxisUnit)); RaisePropertyChanged(nameof(EllipseMinimumText)); RaisePropertyChanged(nameof(EllipseMaximumText)); RaisePropertyChanged(nameof(EllipseAverageText)); RaisePropertyChanged(nameof(EllipseMajorAxisText)); RaisePropertyChanged(nameof(EllipseMinorAxisText)); RaisePropertyChanged(nameof(EllipseStatisticsDetailsText)); RaisePropertyChanged(nameof(EllipseOverlayLabelText)); RaisePropertyChanged(nameof(EllipseSummaryText)); RaisePropertyChanged(nameof(LabelText));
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

        private void RaiseRectangleDisplayPropertiesChanged()
        {
            if (MeasurementType != MeasurementType.Rectangle) return;
            RaisePropertyChanged(nameof(RectangleWidthText)); RaisePropertyChanged(nameof(RectangleHeightText)); RaisePropertyChanged(nameof(RectangleDimensionsText)); RaisePropertyChanged(nameof(RectangleOverlayLabelText)); RaisePropertyChanged(nameof(RectangleSummaryText)); RaisePropertyChanged(nameof(LabelText)); RaisePropertyChanged(nameof(DisplayTitle));
        }

        private void RaiseRectangleGeometryChanged()
        {
            RaisePropertyChanged(nameof(RectangleData)); RaisePropertyChanged(nameof(RectangleWidth)); RaisePropertyChanged(nameof(RectangleHeight)); RaisePropertyChanged(nameof(RectangleWidthText)); RaisePropertyChanged(nameof(RectangleHeightText)); RaisePropertyChanged(nameof(RectangleOrientationDegrees)); RaisePropertyChanged(nameof(RectangleOrientationText)); RaisePropertyChanged(nameof(RectangleDimensionsText)); RaisePropertyChanged(nameof(RectangleCenterImageX)); RaisePropertyChanged(nameof(RectangleCenterImageY)); RaisePropertyChanged(nameof(RectangleImagePositionXText)); RaisePropertyChanged(nameof(RectangleImagePositionYText)); RaisePropertyChanged(nameof(RectangleOverlayLabelText)); RaisePropertyChanged(nameof(RectangleSummaryText)); RaisePropertyChanged(nameof(LabelText)); RaisePropertyChanged(nameof(DisplayTitle));
        }

        private void RaisePolygonStatisticsChanged()
        {
            RaisePropertyChanged(nameof(PolygonArea)); RaisePropertyChanged(nameof(PolygonPerimeter)); RaisePropertyChanged(nameof(PolygonPixelCount)); RaisePropertyChanged(nameof(PolygonMinimum)); RaisePropertyChanged(nameof(PolygonMaximum)); RaisePropertyChanged(nameof(PolygonAverage)); RaisePropertyChanged(nameof(HasPolygonStatistics)); RaisePropertyChanged(nameof(PolygonAreaText)); RaisePropertyChanged(nameof(PolygonPerimeterText)); RaisePropertyChanged(nameof(PolygonMinimumText)); RaisePropertyChanged(nameof(PolygonMaximumText)); RaisePropertyChanged(nameof(PolygonAverageText)); RaisePropertyChanged(nameof(PolygonSummaryText)); RaisePropertyChanged(nameof(LabelText));
        }

        private void RaiseRectangleStatisticsChanged()
        {
            RaisePropertyChanged(nameof(RectanglePixelCount)); RaisePropertyChanged(nameof(RectangleMinimum)); RaisePropertyChanged(nameof(RectangleMaximum)); RaisePropertyChanged(nameof(RectangleAverage)); RaisePropertyChanged(nameof(HasRectangleStatistics)); RaisePropertyChanged(nameof(RectangleMinimumText)); RaisePropertyChanged(nameof(RectangleMaximumText)); RaisePropertyChanged(nameof(RectangleAverageText)); RaisePropertyChanged(nameof(RectangleStatisticsDetailsText)); RaisePropertyChanged(nameof(RectangleOverlayLabelText)); RaisePropertyChanged(nameof(RectangleSummaryText)); RaisePropertyChanged(nameof(LabelText));
        }

        private void Touch() => ModifiedAt = DateTime.UtcNow;
    }
}