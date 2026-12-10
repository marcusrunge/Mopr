using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test.Application.Localization;

public sealed class ApplicationCulturesTests
{
    [Theory]
    [InlineData("de", ApplicationCultures.German)]
    [InlineData("de-DE", ApplicationCultures.German)]
    [InlineData("en", ApplicationCultures.English)]
    [InlineData("en-US", ApplicationCultures.English)]
    public void Normalize_WithSupportedCulture_ReturnsCanonicalName(string value, string expected) => Assert.Equal(expected, ApplicationCultures.Normalize(value));

    [Theory]
    [InlineData("")]
    [InlineData("en-GB")]
    [InlineData("fr-FR")]
    public void Normalize_WithUnsupportedCulture_ReturnsNull(string value) => Assert.Null(ApplicationCultures.Normalize(value));

    [Theory]
    [InlineData("de-DE", ApplicationCultures.German)]
    [InlineData("en-GB", ApplicationCultures.English)]
    [InlineData("fr-FR", ApplicationCultures.English)]
    public void GetFallbackName_MapsOperatingSystemCulture(string value, string expected) => Assert.Equal(expected, ApplicationCultures.GetFallbackName(CultureInfo.GetCultureInfo(value)));
}
