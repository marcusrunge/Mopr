using MarcusRunge.Mopr.Workbench.Services.Miras.Models;
using System.Globalization;
using Xunit;
using Resources = MarcusRunge.Mopr.Workbench.Services.Miras.Properties.Resources;

namespace MarcusRunge.Mopr.Workbench.Services.Miras.Test;

public sealed class MirasUserMessageLocalizationTests
{
    [Theory]
    [InlineData("de-DE")]
    [InlineData("en-US")]
    public void ResourceIdentity_ResolvesWithoutMutatingOriginalMessage(string cultureName)
    {
        var message = new MirasUserMessage { Title = "original", TitleResourceKey = nameof(Resources.MirasIssueType_RepositoryUnavailable) };
        var culture = CultureInfo.GetCultureInfo(cultureName);
        Assert.False(string.IsNullOrWhiteSpace(Resources.ResourceManager.GetString(message.TitleResourceKey, culture)));
        Assert.Equal("original", message.Title);
    }
}
