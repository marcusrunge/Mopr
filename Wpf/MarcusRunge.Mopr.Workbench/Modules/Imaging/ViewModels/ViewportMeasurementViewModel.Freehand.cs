using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed partial class ViewportMeasurementViewModel
    {
        private FreehandMeasurementData? _freehandData;
        private FreehandRoiStatistics _freehandStatistics;
        private readonly List<Point2D> _freehandDraftPoints = [];

        public FreehandMeasurementData? FreehandData => _freehandData?.CreateValidatedCopy();
        public IReadOnlyList<Point2D> FreehandDraftPoints => [.. _freehandDraftPoints.Select(CloneFreehandPoint)];
        public bool CanCompleteFreehand => MeasurementType == MeasurementType.Freehand && _freehandDraftPoints.Count >= 3;
        public double? FreehandArea => _freehandData is null ? null : FreehandOverlayGeometry.FromData(_freehandData).Area;
        public double? FreehandPerimeter => _freehandData is null ? null : FreehandOverlayGeometry.FromData(_freehandData).Perimeter;
        public long FreehandPixelCount => _freehandStatistics.PixelCount;
        public string FreehandSummaryText => _freehandData is null ? string.Empty : $"A={FreehandArea:0.##}, P={FreehandPerimeter:0.##}, n={FreehandPixelCount}, min={FormatFreehandStatistic(_freehandStatistics.Minimum)}, max={FormatFreehandStatistic(_freehandStatistics.Maximum)}, avg={FormatFreehandStatistic(_freehandStatistics.Average)}";

        public static ViewportMeasurementViewModel CreateNewFreehandDraft(Point2D point)
        {
            ValidatePoint(point, nameof(point));
            var measurement = new ViewportMeasurementViewModel(Guid.NewGuid(), MeasurementType.Freehand, point, DateTime.UtcNow, null);
            measurement._freehandDraftPoints.Add(CloneFreehandPoint(point));
            return measurement;
        }

        public static ViewportMeasurementViewModel CreateLoadedFreehand(Guid entityId, FreehandMeasurementData data, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc)
        {
            ArgumentNullException.ThrowIfNull(data);
            FreehandMeasurementData copy = data.CreateValidatedCopy();
            var measurement = new ViewportMeasurementViewModel(entityId, MeasurementType.Freehand, copy.Points[0], createdAtUtc, modifiedAtUtc) { _freehandData = copy, Title = title, Description = description };
            return measurement;
        }

        public bool AddFreehandDraftPoint(double imageX, double imageY)
        {
            if (!double.IsFinite(imageX) || !double.IsFinite(imageY) || _freehandData is not null) return false;
            var point = new Point2D { X = imageX, Y = imageY };
            if (_freehandDraftPoints.Count > 0)
            {
                Point2D previous = _freehandDraftPoints[^1];
                double deltaX = point.X - previous.X, deltaY = point.Y - previous.Y;
                if (deltaX * deltaX + deltaY * deltaY < FreehandPointReducer.DefaultMinimumDistance * FreehandPointReducer.DefaultMinimumDistance) return false;
            }
            _freehandDraftPoints.Add(point);
            RaisePropertyChanged(nameof(FreehandDraftPoints));
            RaisePropertyChanged(nameof(CanCompleteFreehand));
            return true;
        }

        public bool CompleteFreehand()
        {
            if (!CanCompleteFreehand) return false;
            try
            {
                IReadOnlyList<Point2D> reduced = FreehandPointReducer.Reduce(_freehandDraftPoints);
                _freehandData = new FreehandMeasurementData { Points = [.. reduced.Select(CloneFreehandPoint)] }.CreateValidatedCopy();
            }
            catch (ArgumentException)
            {
                return false;
            }
            _freehandDraftPoints.Clear();
            Touch();
            RaiseFreehandPropertiesChanged();
            return true;
        }

        internal void RefreshFreehandStatistics(DicomImageFrame? frame)
        {
            _freehandStatistics = FreehandRoiStatisticsCalculator.Calculate(frame, _freehandData);
            RaiseFreehandPropertiesChanged();
        }

        private void RaiseFreehandPropertiesChanged()
        {
            RaisePropertyChanged(nameof(FreehandData));
            RaisePropertyChanged(nameof(FreehandDraftPoints));
            RaisePropertyChanged(nameof(CanCompleteFreehand));
            RaisePropertyChanged(nameof(FreehandArea));
            RaisePropertyChanged(nameof(FreehandPerimeter));
            RaisePropertyChanged(nameof(FreehandPixelCount));
            RaisePropertyChanged(nameof(FreehandSummaryText));
            RaisePropertyChanged(nameof(LabelText));
            RaisePropertyChanged(nameof(IsComplete));
        }

        private static Point2D CloneFreehandPoint(Point2D point) => new() { X = point.X, Y = point.Y };
        private static string FormatFreehandStatistic(double? value) => value.HasValue ? value.Value.ToString("0.##", CultureInfo.CurrentCulture) : "-";
    }
}
