using MarcusRunge.Mopr.Workbench.Modules.Miras.Properties;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Miras.Test.ViewModels;

public sealed class MirasLocalizedStatusResourceTests
{
    [Theory]
    [InlineData("MirasActionRequiredCorrectionRunning")]
    [InlineData("MirasActionRequiredDeferredForSession")]
    [InlineData("MirasActionRequiredCorrectionFailed")]
    [InlineData("MirasActionRequiredRepositoryValidationFailed")]
    public void StatusResource_ResolvesInBothSupportedCultures(string key)
    {
        var german = Resources.ResourceManager.GetString(key, CultureInfo.GetCultureInfo("de-DE"));
        var english = Resources.ResourceManager.GetString(key, CultureInfo.GetCultureInfo("en-US"));
        Assert.False(string.IsNullOrWhiteSpace(german));
        Assert.False(string.IsNullOrWhiteSpace(english));
        Assert.NotEqual(german, english);
    }
}
