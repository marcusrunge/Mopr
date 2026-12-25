using MarcusRunge.Mopr.Workbench.Application.Localization;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Test.Application.Localization;

[CollectionDefinition("ApplicationCultureBootstrapper", DisableParallelization = true)]
public sealed class ApplicationCultureBootstrapperCollection;

[Collection("ApplicationCultureBootstrapper")]
public sealed class ApplicationCultureBootstrapperTests
{
    [Theory]
    [InlineData(null, "de-DE", ApplicationCultures.German)]
    [InlineData(null, "en-US", ApplicationCultures.English)]
    [InlineData(null, "fr-FR", ApplicationCultures.English)]
    [InlineData("en-US", "de-DE", ApplicationCultures.English)]
    [InlineData("de-DE", "en-US", ApplicationCultures.German)]
    [InlineData("invalid", "de-DE", ApplicationCultures.German)]
    public void ApplyInitialCulture_RespectsPreferenceThenWindowsUserCulture(string? storedCulture, string windowsCulture, string expected)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        var previousDefaultCulture = CultureInfo.DefaultThreadCurrentCulture;
        var previousDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
        var store = new PreferenceStore(storedCulture);

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(windowsCulture);
            var result = new ApplicationCultureBootstrapper(store).ApplyInitialCulture(TestContext.Current.CancellationToken);

            Assert.Equal(expected, result.Culture.Name);
            Assert.Equal(expected, CultureInfo.CurrentUICulture.Name);
            Assert.Null(result.LoadException);
            Assert.Equal(1, store.LoadCount);
            Assert.Equal(0, store.SaveCount);
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentCulture = previousDefaultCulture;
            CultureInfo.DefaultThreadCurrentUICulture = previousDefaultUiCulture;
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    private sealed class PreferenceStore(string? storedCulture) : IUserLocalizationPreferenceStore
    {
        public int LoadCount { get; private set; }
        public int SaveCount { get; private set; }

        public Task<string?> LoadCultureNameAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadCount++;
            return Task.FromResult(storedCulture);
        }

        public Task SaveCultureNameAsync(string cultureName, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SaveCount++;
            return Task.CompletedTask;
        }
    }
}
