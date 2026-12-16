using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Converters;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.Converters;

public sealed class ViewportStatusCultureConverterTests
{
    [Theory]
    [InlineData("de-DE", "Werkzeug: Keins")]
    [InlineData("en-US", "Tool: None")]
    public void Tool_UsesExplicitCulture(string name, string expected)
    {
        var culture = CultureInfo.GetCultureInfo(name);
        var converter = new ViewportStatusCultureConverter();
        Assert.Equal(expected, converter.Convert([ImagingTool.None, culture], typeof(string), "Tool", culture));
    }

    [Theory]
    [InlineData("de-DE", "Single.Main", "Viewport: Einzelansicht")]
    [InlineData("en-US", "Single.Main", "Viewport: Single")]
    [InlineData("de-DE", "Asc.Axial", "Viewport: Axial")]
    [InlineData("en-US", "TwoByTwo.Viewport1", "Viewport: Viewport 1")]
    public void Viewport_UsesStableIdAndExplicitCulture(string cultureName, string viewportId, string expected)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var converter = new ViewportStatusCultureConverter();
        Assert.Equal(expected, converter.Convert([viewportId, culture], typeof(string), "Viewport", culture));
    }

    [Fact]
    public void Viewport_SwitchingCultureDoesNotModifyIdentity()
    {
        const string viewportId = "Single.Main";
        var converter = new ViewportStatusCultureConverter();
        var german = CultureInfo.GetCultureInfo("de-DE");
        var english = CultureInfo.GetCultureInfo("en-US");
        Assert.Equal("Viewport: Einzelansicht", converter.Convert([viewportId, german], typeof(string), "Viewport", german));
        Assert.Equal("Viewport: Single", converter.Convert([viewportId, english], typeof(string), "Viewport", english));
        Assert.Equal("Single.Main", viewportId);
    }

    [Theory]
    [InlineData("de-DE", "Einzelansicht", "Keine Serien")]
    [InlineData("en-US", "Single", "No series")]
    public void EmptyViewport_HeaderAndSubtitleUseSelectedCulture(string cultureName, string expectedTitle, string expectedSubtitle)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var converter = new ViewportStatusCultureConverter();
        Assert.Equal(expectedTitle, converter.Convert(["Single.Main", null!, culture], typeof(string), "Header", culture));
        Assert.Equal(expectedSubtitle, converter.Convert([null!, 0, culture], typeof(string), "Subtitle", culture));
    }

    [Fact]
    public void LoadedSeries_HeaderPreservesActualSeriesName()
    {
        var culture = CultureInfo.GetCultureInfo("de-DE");
        var converter = new ViewportStatusCultureConverter();
        Assert.Equal("Original Series Name", converter.Convert(["Single.Main", "Original Series Name", culture], typeof(string), "Header", culture));
    }
}
