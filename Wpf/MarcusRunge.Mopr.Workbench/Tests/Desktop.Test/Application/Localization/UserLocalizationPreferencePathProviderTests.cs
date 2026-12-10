using MarcusRunge.Mopr.Workbench.Application.Localization;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test.Application.Localization;

public sealed class UserLocalizationPreferencePathProviderTests
{
    [Fact]
    public void Constructor_CreatesExpectedUserProfilePaths()
    {
        var provider = new UserLocalizationPreferencePathProvider(@"C:\Users\Marcus\AppData\Local");
        Assert.Equal(@"C:\Users\Marcus\AppData\Local\MarcusRunge\MOPR", provider.PreferenceDirectoryPath);
        Assert.Equal(@"C:\Users\Marcus\AppData\Local\MarcusRunge\MOPR\UserPreferences.json", provider.PreferenceFilePath);
    }
}
