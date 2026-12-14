using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Converters;

/// <summary>
/// Resolves a measurement's display title using the active application culture without changing its stored title.
/// </summary>
public sealed class MeasurementTitleCultureConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not ViewportMeasurementViewModel measurement || values[1] is not CultureInfo currentCulture) return DependencyProperty.UnsetValue;
        if (measurement.MeasurementType == MeasurementType.Annotation) return measurement.DisplayTitle;
        if (!string.IsNullOrWhiteSpace(measurement.Title)) return measurement.Title;

        var key = measurement.MeasurementType switch
        {
            MeasurementType.Angle => "Measurement_AngleDefaultTitle",
            MeasurementType.Rectangle => "Measurement_RectangleDefaultTitle",
            _ => null
        };
        if (key is not null) return Resolve(key, currentCulture);
        if (measurement.DistanceMillimeters is double millimeters) return string.Format(currentCulture, Resolve("Measurement_DefaultTitleMillimeterFormat", currentCulture), millimeters);
        if (measurement.DistancePixels is double pixels) return string.Format(currentCulture, Resolve("Measurement_DefaultTitlePixelFormat", currentCulture), pixels);
        return Resolve("Measurement_DefaultTitle", currentCulture);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => [Binding.DoNothing, Binding.DoNothing];

    private static string Resolve(string key, CultureInfo culture) => Resources.ResourceManager.GetString(key, culture) ?? throw new InvalidOperationException($"Missing imaging resource '{key}'.");
}
