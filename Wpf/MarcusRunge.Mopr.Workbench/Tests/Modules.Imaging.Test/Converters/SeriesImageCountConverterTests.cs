using MarcusRunge.Mopr.Workbench.Modules.Imaging.Converters;
using System.Globalization;
using System.Windows;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Converters;

public sealed class SeriesImageCountConverterTests
{
    private readonly SeriesImageCountConverter _converter = new();

    [Theory]
    [InlineData("de-DE", 0, "0 Bilder")]
    [InlineData("de-DE", 1, "1 Bild")]
    [InlineData("de-DE", 2, "2 Bilder")]
    [InlineData("en-US", 0, "0 images")]
    [InlineData("en-US", 1, "1 image")]
    [InlineData("en-US", 2, "2 images")]
    public void Convert_FormatsImageCountForRequestedCulture(string cultureName, int count, string expected)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        Assert.Equal(expected, _converter.Convert([count, culture], typeof(string), null!, culture));
    }

    [Fact]
    public void Convert_UsesUpdatedCultureWithoutChangingCount()
    {
        var german = CultureInfo.GetCultureInfo("de-DE");
        var english = CultureInfo.GetCultureInfo("en-US");
        Assert.Equal("1 Bild", _converter.Convert([1, german], typeof(string), null!, german));
        Assert.Equal("1 image", _converter.Convert([1, english], typeof(string), null!, english));
    }

    [Fact]
    public void Convert_InvalidInput_ReturnsUnsetValue() => Assert.Same(DependencyProperty.UnsetValue, _converter.Convert(["1", CultureInfo.InvariantCulture], typeof(string), null!, CultureInfo.InvariantCulture));
}
