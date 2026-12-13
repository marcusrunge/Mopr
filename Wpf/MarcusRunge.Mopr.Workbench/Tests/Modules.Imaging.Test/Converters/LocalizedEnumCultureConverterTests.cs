using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Converters;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Converters;

public sealed class LocalizedEnumCultureConverterTests
{
    [Fact]
    public void Convert_UsesTheCultureBindingWithoutChangingTheEnum()
    {
        var converter = new LocalizedEnumCultureConverter();
        var value = MeasurementType.Length;
        var german = CultureInfo.GetCultureInfo("de-DE");
        var english = CultureInfo.GetCultureInfo("en-US");
        var germanText = converter.Convert([value, german], typeof(string), null!, german);
        var englishText = converter.Convert([value, english], typeof(string), null!, english);
        Assert.Equal("Länge", germanText);
        Assert.Equal("Length", englishText);
        Assert.Equal(MeasurementType.Length, value);
    }
}
