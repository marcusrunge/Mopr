using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Converters;

/// <summary>
/// Formats a series image count for the current application culture without modifying the series model.
/// </summary>
public sealed class SeriesImageCountConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not int count || values[1] is not CultureInfo applicationCulture) return DependencyProperty.UnsetValue;
        var format = count == 1 ? Resources.ResourceManager.GetString("Series_ImageCountSingular", applicationCulture) : Resources.ResourceManager.GetString("Series_ImageCountPlural", applicationCulture);
        if (format is null) return DependencyProperty.UnsetValue;
        return string.Format(applicationCulture, format, count);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => [Binding.DoNothing, Binding.DoNothing];
}
