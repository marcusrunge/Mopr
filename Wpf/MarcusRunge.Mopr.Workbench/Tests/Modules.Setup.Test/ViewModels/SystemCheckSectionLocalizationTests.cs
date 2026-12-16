using MarcusRunge.Mopr.Workbench.Modules.Setup.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Application.Enums;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.SystemCheck;
using System.Globalization;
using Xunit;
using ApplicationResources = MarcusRunge.Mopr.Workbench.Services.Application.Properties.Resources;

namespace MarcusRunge.Mopr.Workbench.Modules.Setup.Test.ViewModels;

public sealed class SystemCheckSectionLocalizationTests
{
    [Theory]
    [InlineData("de-DE")]
    [InlineData("en-US")]
    public void Section_ProjectsSummaryDetailsAndCountUsingExplicitCulture(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var result = new SystemCheckSectionResult(SystemCheckSectionStatus.ActionRequired, "old", ["old detail"], 117)
        {
            SummaryResourceKey = nameof(ApplicationResources.SystemCheck_PersistenceActionRequired),
            DisplayDetails = [new SystemCheckDisplayMessage(nameof(ApplicationResources.SystemCheck_PersistenceIssueCount), [2])]
        };
        var section = new SystemCheckSectionViewModel("Persistence", result, culture);
        Assert.Equal(ApplicationResources.ResourceManager.GetString(result.SummaryResourceKey, culture), section.Summary);
        Assert.Equal(string.Format(culture, ApplicationResources.ResourceManager.GetString("SystemCheck_PersistenceIssueCount", culture)!, 2), Assert.Single(section.Details));
        Assert.Contains("117", section.ScannedItemsDisplayText);
        Assert.Equal(117, section.ScannedItems);
        Assert.Equal(SystemCheckSectionStatus.ActionRequired, section.Status);
    }
}
