using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal readonly record struct RectangleRoiStatistics(int PixelCount, double? Minimum, double? Maximum, double? Average)
    {
        public bool HasValues => PixelCount > 0 && Minimum.HasValue && Maximum.HasValue && Average.HasValue;
    }

    internal static class RectangleRoiStatisticsCalculator
    {
        public static RectangleRoiStatistics Calculate(DicomImageFrame? frame, RectangleMeasurementData? rectangleData)
        {
            if (frame is null || rectangleData is null || frame.Width <= 0 || frame.Height <= 0) return default;
            long expectedLength = (long)frame.Width * frame.Height;
            if (expectedLength != frame.Values.Length) return default;

            RectangleOverlayGeometry geometry;
            try
            {
                geometry = RectangleOverlayGeometry.Create(rectangleData);
            }
            catch (ArgumentException)
            {
                return default;
            }

            double minX = geometry.CornersImage.Min(point => point.X);
            double maxX = geometry.CornersImage.Max(point => point.X);
            double minY = geometry.CornersImage.Min(point => point.Y);
            double maxY = geometry.CornersImage.Max(point => point.Y);
            if (maxX < 0.5 || minX > frame.Width - 0.5 || maxY < 0.5 || minY > frame.Height - 0.5) return default;
            int startX = (int)Math.Clamp(Math.Ceiling(minX - 0.5), 0.0, frame.Width - 1.0);
            int endX = (int)Math.Clamp(Math.Floor(maxX - 0.5), 0.0, frame.Width - 1.0);
            int startY = (int)Math.Clamp(Math.Ceiling(minY - 0.5), 0.0, frame.Height - 1.0);
            int endY = (int)Math.Clamp(Math.Floor(maxY - 0.5), 0.0, frame.Height - 1.0);
            if (startX > endX || startY > endY) return default;

            int count = 0;
            double minimum = double.PositiveInfinity;
            double maximum = double.NegativeInfinity;
            double average = 0;
            for (int y = startY; y <= endY; y++)
            {
                int rowOffset = y * frame.Width;
                for (int x = startX; x <= endX; x++)
                {
                    var local = geometry.ImageToLocal(new System.Windows.Point(x + 0.5, y + 0.5));
                    if (Math.Abs(local.X) > geometry.Width / 2.0 || Math.Abs(local.Y) > geometry.Height / 2.0) continue;
                    double value = frame.Values[rowOffset + x];
                    if (!double.IsFinite(value)) continue;
                    count++;
                    minimum = Math.Min(minimum, value);
                    maximum = Math.Max(maximum, value);
                    average = count == 1 ? value : average * ((count - 1.0) / count) + value / count;
                }
            }

            return count == 0 || !double.IsFinite(average) ? default : new RectangleRoiStatistics(count, minimum, maximum, average);
        }
    }
}
