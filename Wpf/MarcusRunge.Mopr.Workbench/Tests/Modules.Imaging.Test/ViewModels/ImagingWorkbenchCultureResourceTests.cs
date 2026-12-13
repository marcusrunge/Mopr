using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using System.Globalization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels;

public sealed class ImagingWorkbenchCultureResourceTests
{
    [Theory]
    [InlineData("de-DE", "Studie", "Serie")]
    [InlineData("en-US", "Study", "Series")]
    public void HeadingResources_ResolveFromExplicitApplicationCulture(string cultureName, string expectedStudy, string expectedSeries)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        Assert.Equal(expectedStudy, Resources.ResourceManager.GetString("Workbench_Study", culture));
        Assert.Equal(expectedSeries, Resources.ResourceManager.GetString("Workbench_CurrentSeries", culture));
    }
}
