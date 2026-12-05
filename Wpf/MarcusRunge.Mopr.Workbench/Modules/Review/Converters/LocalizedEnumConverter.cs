using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;

namespace MarcusRunge.Mopr.Workbench.Modules.Review.Converters
{
    public sealed class LocalizedEnumConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is Enum enumValue ? TypeDescriptor.GetConverter(enumValue.GetType()).ConvertToString(null, CultureInfo.CurrentUICulture, enumValue) ?? enumValue.ToString() : string.Empty;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
