using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal enum PolygonMeasurementUnit
    { Pixels, Millimeters }

    internal readonly record struct PolygonRoiStatistics(int PixelCount, double? Minimum, double? Maximum, double? Average, double Area, double Perimeter, PolygonMeasurementUnit Unit)
    {
        public bool HasValues => PixelCount > 0 && Minimum.HasValue && Maximum.HasValue && Average.HasValue;
    }

    internal static class PolygonRoiStatisticsCalculator
    {
        public static PolygonRoiStatistics Calculate(DicomImageFrame? frame, PolygonMeasurementData? polygonData)
        {
            if (polygonData is null) return Empty();

            PolygonOverlayGeometry geometry;
            try { geometry = PolygonOverlayGeometry.FromData(polygonData); }
            catch (ArgumentException) { return Empty(); }

            (double area, double perimeter, PolygonMeasurementUnit unit) = CalculateMeasurements(frame, geometry);
            if (frame is null || frame.Width <= 0 || frame.Height <= 0 || frame.Values is null || frame.Values.Length != frame.PixelCount) return new PolygonRoiStatistics(0, null, null, null, area, perimeter, unit);

            PolygonBounds bounds = geometry.Bounds;
            int startX = Math.Max(0, (int)Math.Floor(bounds.Left)), endX = Math.Min(frame.Width - 1, (int)Math.Ceiling(bounds.Right) - 1);
            int startY = Math.Max(0, (int)Math.Floor(bounds.Top)), endY = Math.Min(frame.Height - 1, (int)Math.Ceiling(bounds.Bottom) - 1);
            if (startX > endX || startY > endY) return new PolygonRoiStatistics(0, null, null, null, area, perimeter, unit);

            int count = 0;
            double minimum = double.PositiveInfinity, maximum = double.NegativeInfinity, average = 0;
            for (int y = startY; y <= endY; y++)
            {
                int rowOffset = y * frame.Width;
                for (int x = startX; x <= endX; x++)
                {
                    if (!geometry.ContainsImagePoint(new System.Windows.Point(x + 0.5, y + 0.5))) continue;
                    double value = frame.Values[rowOffset + x];
                    if (!double.IsFinite(value)) continue;
                    count++;
                    minimum = Math.Min(minimum, value);
                    maximum = Math.Max(maximum, value);
                    average = count == 1 ? value : average * ((count - 1.0) / count) + value / count;
                }
            }

            return count == 0 ? new PolygonRoiStatistics(0, null, null, null, area, perimeter, unit) : new PolygonRoiStatistics(count, minimum, maximum, average, area, perimeter, unit);
        }

        private static (double Area, double Perimeter, PolygonMeasurementUnit Unit) CalculateMeasurements(DicomImageFrame? frame, PolygonOverlayGeometry geometry)
        {
            if (!IsValidSpacing(frame?.PixelSpacingX) || !IsValidSpacing(frame?.PixelSpacingY)) return (geometry.Area, geometry.Perimeter, PolygonMeasurementUnit.Pixels);
            double spacingX = frame!.PixelSpacingX!.Value, spacingY = frame.PixelSpacingY!.Value, perimeter = 0;
            for (int index = 0; index < geometry.Points.Count; index++)
            {
                System.Windows.Point current = geometry.Points[index], next = geometry.Points[(index + 1) % geometry.Points.Count];
                perimeter += Math.Sqrt(Square((next.X - current.X) * spacingX) + Square((next.Y - current.Y) * spacingY));
            }

            return (geometry.Area * spacingX * spacingY, perimeter, PolygonMeasurementUnit.Millimeters);
        }

        private static PolygonRoiStatistics Empty() => new(0, null, null, null, 0, 0, PolygonMeasurementUnit.Pixels);

        private static bool IsValidSpacing(double? value) => value.HasValue && double.IsFinite(value.Value) && value.Value > 0;

        private static double Square(double value) => value * value;
    }
}