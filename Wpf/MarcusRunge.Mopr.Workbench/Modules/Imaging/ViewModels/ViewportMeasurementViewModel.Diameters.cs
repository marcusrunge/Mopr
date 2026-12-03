using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed partial class ViewportMeasurementViewModel
    {
        public double? MinimumDiameter => TryGetDiameterStatistics(out RoiDiameterStatistics statistics) ? statistics.MinimumFeret : null;
        public double? MaximumDiameter => TryGetDiameterStatistics(out RoiDiameterStatistics statistics) ? statistics.MaximumFeret : null;
        public double? MeanDiameter => TryGetDiameterStatistics(out RoiDiameterStatistics statistics) ? statistics.MeanFeret : null;
        public double? EquivalentCircularDiameter => TryGetDiameterStatistics(out RoiDiameterStatistics statistics) ? statistics.EquivalentCircular : null;
        public string MinimumDiameterText => FormatDiameter(MinimumDiameter);
        public string MaximumDiameterText => FormatDiameter(MaximumDiameter);
        public string MeanDiameterText => FormatDiameter(MeanDiameter);
        public string EquivalentCircularDiameterText => FormatDiameter(EquivalentCircularDiameter);

        private bool TryGetDiameterStatistics(out RoiDiameterStatistics statistics)
        {
            IReadOnlyList<Point2D>? contour = CreateDiameterContour();
            double? area = MeasurementType switch
            {
                MeasurementType.Ellipse when _ellipseData is not null => Math.PI * _ellipseData.Width * _ellipseData.Height / 4,
                MeasurementType.Rectangle when _rectangleData is not null => _rectangleData.Width * _rectangleData.Height,
                MeasurementType.Polygon when _polygonData is not null => PolygonOverlayGeometry.FromData(_polygonData).Area,
                MeasurementType.Freehand when _freehandData is not null => FreehandOverlayGeometry.FromData(_freehandData).Area,
                _ => null
            };
            if (contour is null || !area.HasValue || area.Value <= 0) { statistics = default; return false; }
            statistics = RoiDiameterCalculator.Calculate(contour, area.Value, PixelSpacingX, PixelSpacingY);
            return true;
        }

        private IReadOnlyList<Point2D>? CreateDiameterContour() => MeasurementType switch
        {
            MeasurementType.Polygon when _polygonData is not null => [.. _polygonData.Points.Select(CloneDiameterPoint)],
            MeasurementType.Freehand when _freehandData is not null => [.. _freehandData.Points.Select(CloneDiameterPoint)],
            MeasurementType.Rectangle when _rectangleData is not null => CreateRectangleContour(),
            MeasurementType.Ellipse when _ellipseData is not null => CreateEllipseContour(),
            _ => null
        };

        private IReadOnlyList<Point2D> CreateRectangleContour()
        {
            RectangleOverlayGeometry geometry = RectangleOverlayGeometry.Create(_rectangleData!);
            return [.. geometry.CornersImage.Select(point => new Point2D { X = point.X, Y = point.Y })];
        }

        private IReadOnlyList<Point2D> CreateEllipseContour()
        {
            const int sampleCount = 180;
            double radians = _ellipseData!.RotationDegrees * Math.PI / 180, cosine = Math.Cos(radians), sine = Math.Sin(radians);
            double radiusX = _ellipseData.Width / 2, radiusY = _ellipseData.Height / 2;
            return [.. Enumerable.Range(0, sampleCount).Select(index =>
            {
                double angle = index * 2 * Math.PI / sampleCount, localX = radiusX * Math.Cos(angle), localY = radiusY * Math.Sin(angle);
                return new Point2D { X = _ellipseData.Center.X + localX * cosine - localY * sine, Y = _ellipseData.Center.Y + localX * sine + localY * cosine };
            })];
        }

        private string FormatDiameter(double? value)
        {
            if (!value.HasValue) return "-";
            string unit = PixelSpacingX.HasValue && PixelSpacingY.HasValue ? "mm" : "px";
            return $"{value.Value.ToString("F2", CultureInfo.CurrentCulture)} {unit}";
        }

        private static Point2D CloneDiameterPoint(Point2D point) => new() { X = point.X, Y = point.Y };
    }
}
