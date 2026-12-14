using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using System.Globalization;
using Xunit;
using CoreResources = MarcusRunge.Mopr.Workbench.Services.Core.Properties.Resources;

namespace MarcusRunge.Mopr.Workbench.Test.ViewModels;

public sealed class GlobalLocalizedStatusResourceTests
{
    [Theory]
    [InlineData("de-DE", "Scan abgeschlossen")]
    [InlineData("en-US", "Scan completed")]
    public void ScanCompletedResource_ResolvesWithoutDependingOnThreadCulture(string cultureName, string expected)
    {
        var progress = new ImagingStudyLoadProgress("original text", 32, 32, "ImagingStudyService_ScanCompletedProgress");
        Assert.Equal(expected, CoreResources.ResourceManager.GetString(progress.ResourceKey!, CultureInfo.GetCultureInfo(cultureName)));
        Assert.Equal(32, progress.TotalFiles);
    }
}
