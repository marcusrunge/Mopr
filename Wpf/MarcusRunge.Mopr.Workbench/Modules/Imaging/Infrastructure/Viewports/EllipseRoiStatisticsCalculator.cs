using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Infrastructure.Viewports
{
    internal enum EllipseAxisUnit
    { Pixels, Millimeters }

    internal readonly record struct EllipseRoiStatistics(int PixelCount, double? Minimum, double? Maximum, double? Average, double MajorAxis, double MinorAxis, EllipseAxisUnit AxisUnit)
    {
        public bool HasValues => PixelCount > 0 && Minimum.HasValue && Maximum.HasValue && Average.HasValue;
    }

    internal static class EllipseRoiStatisticsCalculator
    {
        public static EllipseRoiStatistics Calculate(DicomImageFrame? frame, EllipseMeasurementData? ellipseData)
        {
            if (frame is null || ellipseData is null || frame.Width <= 0 || frame.Height <= 0) return default;

            long expectedLength = (long)frame.Width * frame.Height;
            if (expectedLength != frame.Values.Length) return default;

            EllipseOverlayGeometry geometry;
            try
            {
                geometry = EllipseOverlayGeometry.Create(ellipseData);
            }
            catch (ArgumentException)
            {
                return default;
            }

            EllipseAxisMeasurements axes = CalculateAxes(frame, geometry);
            GetImageBounds(geometry, out double minX, out double maxX, out double minY, out double maxY);

            if (maxX < 0.5 || minX > frame.Width - 0.5 || maxY < 0.5 || minY > frame.Height - 0.5)
            {
                return new EllipseRoiStatistics(0, null, null, null, axes.MajorAxis, axes.MinorAxis, axes.Unit);
            }

            int startX = (int)Math.Clamp(Math.Ceiling(minX - 0.5), 0.0, frame.Width - 1.0);
            int endX = (int)Math.Clamp(Math.Floor(maxX - 0.5), 0.0, frame.Width - 1.0);
            int startY = (int)Math.Clamp(Math.Ceiling(minY - 0.5), 0.0, frame.Height - 1.0);
            int endY = (int)Math.Clamp(Math.Floor(maxY - 0.5), 0.0, frame.Height - 1.0);

            if (startX > endX || startY > endY)
            {
                return new EllipseRoiStatistics(0, null, null, null, axes.MajorAxis, axes.MinorAxis, axes.Unit);
            }

            int count = 0;
            double minimum = double.PositiveInfinity;
            double maximum = double.NegativeInfinity;
            double average = 0;

            for (int y = startY; y <= endY; y++)
            {
                int rowOffset = y * frame.Width;

                for (int x = startX; x <= endX; x++)
                {
                    // Rectangle and ellipse ROI use pixel centers so measurements share the same sampling semantics at image boundaries.
                    Point pixelCenter = new(x + 0.5, y + 0.5);
                    if (!geometry.ContainsImagePoint(pixelCenter)) continue;

                    double value = frame.Values[rowOffset + x];
                    if (!double.IsFinite(value)) continue;

                    count++;
                    minimum = Math.Min(minimum, value);
                    maximum = Math.Max(maximum, value);
                    average = count == 1 ? value : average * ((count - 1.0) / count) + value / count;
                }
            }

            return count == 0 || !double.IsFinite(average) ? new EllipseRoiStatistics(0, null, null, null, axes.MajorAxis, axes.MinorAxis, axes.Unit) : new EllipseRoiStatistics(count, minimum, maximum, average, axes.MajorAxis, axes.MinorAxis, axes.Unit);
        }

        private static EllipseAxisMeasurements CalculateAxes(DicomImageFrame frame, EllipseOverlayGeometry geometry)
        {
            if (!IsValidPixelSpacing(frame.PixelSpacingX) || !IsValidPixelSpacing(frame.PixelSpacingY))
            {
                return new EllipseAxisMeasurements(geometry.MajorAxisLength, geometry.MinorAxisLength, EllipseAxisUnit.Pixels);
            }

            double angle = geometry.RotationDegrees * Math.PI / 180.0;
            double cosine = Math.Cos(angle), sine = Math.Sin(angle);
            double widthMillimeters = geometry.Width * Math.Sqrt(Square(cosine * frame.PixelSpacingX!.Value) + Square(sine * frame.PixelSpacingY!.Value));
            double heightMillimeters = geometry.Height * Math.Sqrt(Square(sine * frame.PixelSpacingX.Value) + Square(cosine * frame.PixelSpacingY.Value));

            return new EllipseAxisMeasurements(Math.Max(widthMillimeters, heightMillimeters), Math.Min(widthMillimeters, heightMillimeters), EllipseAxisUnit.Millimeters);
        }

        private static void GetImageBounds(EllipseOverlayGeometry geometry, out double minX, out double maxX, out double minY, out double maxY)
        {
            double angle = geometry.RotationDegrees * Math.PI / 180.0;
            double radiusX = geometry.Width / 2.0, radiusY = geometry.Height / 2.0;
            double extentX = Math.Sqrt(Square(radiusX * Math.Cos(angle)) + Square(radiusY * Math.Sin(angle)));
            double extentY = Math.Sqrt(Square(radiusX * Math.Sin(angle)) + Square(radiusY * Math.Cos(angle)));

            minX = geometry.CenterImage.X - extentX;
            maxX = geometry.CenterImage.X + extentX;
            minY = geometry.CenterImage.Y - extentY;
            maxY = geometry.CenterImage.Y + extentY;
        }

        private static bool IsValidPixelSpacing(double? value) => value.HasValue && double.IsFinite(value.Value) && value.Value > 0;

        private static double Square(double value) => value * value;

        private readonly record struct EllipseAxisMeasurements(double MajorAxis, double MinorAxis, EllipseAxisUnit Unit);
    }
}