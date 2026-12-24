using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Review.Converters;
using System.Globalization;

namespace MarcusRunge.Mopr.Workbench.Modules.Review.Test;

public sealed class ReviewEnumLocalizationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Converter_Should_Use_Current_UI_Culture_Without_Modifying_Enum_Values(bool useState)
    {
        var originalCulture = CultureInfo.CurrentUICulture;
        var value = useState ? (Enum)ReviewState.InProgress : ReviewPriority.Urgent;
        var converter = new LocalizedEnumConverter();

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            var german = Assert.IsType<string>(converter.Convert(value, typeof(string), null!, CultureInfo.CurrentUICulture));

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            var english = Assert.IsType<string>(converter.Convert(value, typeof(string), null!, CultureInfo.CurrentUICulture));

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            var germanAgain = Assert.IsType<string>(converter.Convert(value, typeof(string), null!, CultureInfo.CurrentUICulture));

            Assert.NotEqual(german, english);
            Assert.Equal(german, germanAgain);
            Assert.Equal(useState ? (int)ReviewState.InProgress : (int)ReviewPriority.Urgent, System.Convert.ToInt32(value));
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }
}
