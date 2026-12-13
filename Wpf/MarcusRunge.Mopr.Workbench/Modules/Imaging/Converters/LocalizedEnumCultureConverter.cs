using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Converters;

/// <summary>
/// Resolves existing localized enum metadata whenever the application culture binding changes.
/// </summary>
public sealed class LocalizedEnumCultureConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not Enum value || values[1] is not CultureInfo currentCulture) return DependencyProperty.UnsetValue;
        return TypeDescriptor.GetConverter(value.GetType()).ConvertToString(null, currentCulture, value) ?? value.ToString();
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => [Binding.DoNothing, Binding.DoNothing];
}
