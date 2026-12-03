using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal enum FreehandMeasurementUnit
    { Pixels, Millimeters }

    internal readonly record struct FreehandRoiStatistics(int PixelCount, double? Minimum, double? Maximum, double? Average, double Area, double Perimeter, FreehandMeasurementUnit Unit)
    {
        public bool HasValues => PixelCount > 0 && Minimum.HasValue && Maximum.HasValue && Average.HasValue;
    }

    internal static class FreehandRoiStatisticsCalculator
    {
        public static FreehandRoiStatistics Calculate(DicomImageFrame? frame, FreehandMeasurementData? freehandData)
        {
            if (freehandData is null) return Empty();

            FreehandOverlayGeometry geometry;
            try { geometry = FreehandOverlayGeometry.FromData(freehandData); }
            catch (ArgumentException) { return Empty(); }

            (double area, double perimeter, FreehandMeasurementUnit unit) = CalculateMeasurements(frame, geometry);
            if (frame is null || frame.Width <= 0 || frame.Height <= 0 || frame.Values is null || frame.Values.Length != frame.PixelCount) return new FreehandRoiStatistics(0, null, null, null, area, perimeter, unit);

            FreehandBounds bounds = geometry.Bounds;
            int startX = Math.Max(0, (int)Math.Floor(bounds.Left)), endX = Math.Min(frame.Width - 1, (int)Math.Ceiling(bounds.Right) - 1);
            int startY = Math.Max(0, (int)Math.Floor(bounds.Top)), endY = Math.Min(frame.Height - 1, (int)Math.Ceiling(bounds.Bottom) - 1);
            if (startX > endX || startY > endY) return new FreehandRoiStatistics(0, null, null, null, area, perimeter, unit);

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

            return count == 0 ? new FreehandRoiStatistics(0, null, null, null, area, perimeter, unit) : new FreehandRoiStatistics(count, minimum, maximum, average, area, perimeter, unit);
        }

        private static (double Area, double Perimeter, FreehandMeasurementUnit Unit) CalculateMeasurements(DicomImageFrame? frame, FreehandOverlayGeometry geometry)
        {
            if (!IsValidSpacing(frame?.PixelSpacingX) || !IsValidSpacing(frame?.PixelSpacingY)) return (geometry.Area, geometry.Perimeter, FreehandMeasurementUnit.Pixels);
            double spacingX = frame!.PixelSpacingX!.Value, spacingY = frame.PixelSpacingY!.Value, perimeter = 0;
            for (int index = 0; index < geometry.Points.Count; index++)
            {
                System.Windows.Point current = geometry.Points[index], next = geometry.Points[(index + 1) % geometry.Points.Count];
                perimeter += Math.Sqrt(Square((next.X - current.X) * spacingX) + Square((next.Y - current.Y) * spacingY));
            }

            return (geometry.Area * spacingX * spacingY, perimeter, FreehandMeasurementUnit.Millimeters);
        }

        private static FreehandRoiStatistics Empty() => new(0, null, null, null, 0, 0, FreehandMeasurementUnit.Pixels);

        private static bool IsValidSpacing(double? value) => value.HasValue && double.IsFinite(value.Value) && value.Value > 0;

        private static double Square(double value) => value * value;
    }
}