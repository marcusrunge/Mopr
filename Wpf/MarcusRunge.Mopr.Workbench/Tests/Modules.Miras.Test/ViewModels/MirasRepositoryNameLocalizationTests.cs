using MarcusRunge.Mopr.Workbench.Modules.Miras.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Miras.Enums;
using System;
using System.Globalization;
using Xunit;
using Resources = MarcusRunge.Mopr.Workbench.Modules.Miras.Properties.Resources;

namespace MarcusRunge.Mopr.Workbench.Modules.Miras.Test.ViewModels;

public sealed class MirasRepositoryNameLocalizationTests
{
    [Theory]
    [InlineData("de-DE", "Repository-Informationen nicht verfügbar")]
    [InlineData("en-US", "Repository information unavailable")]
    public void UnknownRepositoryResource_ResolvesExplicitCulture(string cultureName, string expected)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        Assert.Equal(expected, Resources.ResourceManager.GetString("MirasActionRequiredUnknownRepository", culture));
    }

    [Fact]
    public void Issue_PreservesTheFallbackOriginSeparatelyFromItsDisplayName()
    {
        var issue = new MirasIssueItemViewModel(Guid.NewGuid(), default(MirasIssueType), default(MirasIssueState), default(MirasRecommendedAction), "title", "description", false, null, "", "", null, null) { IsRepositoryNameFallback = true };
        Assert.True(issue.IsRepositoryNameFallback);
        Assert.Equal(string.Empty, issue.RepositoryName);
    }
}
