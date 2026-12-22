using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Modules.Setup.Properties;
using MarcusRunge.Mopr.Workbench.Modules.Setup.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.UserAdministration;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.UserAdministration;
using Moq;
using System.Globalization;

namespace MarcusRunge.Mopr.Workbench.Modules.Setup.Test.ViewModels;

/// <summary>
/// Verifies dynamic localization without modifying user-administration state.
/// </summary>
public sealed class UserAdministrationCultureTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    [Fact]
    public async Task CultureChanged_WhenEditorIsDirty_PreservesValuesAndConflictStatus()
    {
        var cancellationToken = Xunit.TestContext.Current.CancellationToken;
        var context = new TestContext();

        context.Administration.Setup(service => service.UpdateAsync(It.IsAny<UserAdministrationUpdateRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(UserAdministrationUpdateResult.Conflict());

        await context.WaitUntilLoadedAsync(cancellationToken);

        context.ViewModel.FirstName = "Changed";
        context.ViewModel.LastName = "Modified";

        Assert.True(context.ViewModel.IsDirty);

        context.ViewModel.SaveCommand.Execute();

        await WaitUntilAsync(() => !context.ViewModel.IsBusy && context.ViewModel.StatusText == GetResource(nameof(Resources.UserAdministration_Conflict), German), cancellationToken);

        var selectedUser = context.ViewModel.SelectedUser;
        var initialUserCount = context.ViewModel.Users.Count;

        context.ChangeCulture(English);

        AssertStatus(context.ViewModel, nameof(Resources.UserAdministration_Conflict), English);
        AssertEditorState(context.ViewModel, selectedUser, initialUserCount);

        context.ChangeCulture(German);

        AssertStatus(context.ViewModel, nameof(Resources.UserAdministration_Conflict), German);
        AssertEditorState(context.ViewModel, selectedUser, initialUserCount);

        context.Administration.Verify(service => service.UpdateAsync(It.IsAny<UserAdministrationUpdateRequest>(), It.IsAny<CancellationToken>()), Times.Once);

        context.Administration.Verify(
            service => service.GetAllAsync(It.IsAny<CancellationToken>()),
            Times.Once);

        context.Administration.Verify(service => service.CreateAsync(It.IsAny<UserAdministrationCreateRequest>(), It.IsAny<CancellationToken>()), Times.Never);

        context.Administration.Verify(service => service.DeleteAsync(It.IsAny<UserAdministrationDeleteRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CultureChanged_WhenStatusIsVisible_ReprojectsWithoutExecutingCommands()
    {
        var cancellationToken = Xunit.TestContext.Current.CancellationToken;
        var context = new TestContext();

        await context.WaitUntilLoadedAsync(cancellationToken);

        context.ViewModel.NewCommand.Execute();

        AssertStatus(context.ViewModel, nameof(Resources.UserAdministration_NewInstructions), German);

        var selectedUser = context.ViewModel.SelectedUser;
        var initialUserCount = context.ViewModel.Users.Count;

        context.ChangeCulture(English);

        AssertStatus(context.ViewModel, nameof(Resources.UserAdministration_NewInstructions), English);
        Assert.Same(selectedUser, context.ViewModel.SelectedUser);
        Assert.Equal(initialUserCount, context.ViewModel.Users.Count);
        Assert.True(context.ViewModel.IsCreating);

        context.ChangeCulture(German);

        AssertStatus(context.ViewModel, nameof(Resources.UserAdministration_NewInstructions), German);
        Assert.Same(selectedUser, context.ViewModel.SelectedUser);
        Assert.Equal(initialUserCount, context.ViewModel.Users.Count);

        context.VerifyNoAdministrationChanges();
    }

    private static void AssertEditorState(UserAdministrationViewModel viewModel, UserAdministrationItemViewModel? selectedUser, int userCount)
    {
        Assert.Same(selectedUser, viewModel.SelectedUser);
        Assert.Equal(userCount, viewModel.Users.Count);
        Assert.Equal("Changed", viewModel.FirstName);
        Assert.Equal("Modified", viewModel.LastName);
        Assert.True(viewModel.IsDirty);
        Assert.False(viewModel.IsCreating);
        Assert.False(viewModel.IsBusy);
    }

    private static void AssertStatus(UserAdministrationViewModel viewModel, string resourceKey, CultureInfo culture) => Assert.Equal(GetResource(resourceKey, culture), viewModel.StatusText);

    private static string GetResource(string resourceKey, CultureInfo culture) => Resources.ResourceManager.GetString(resourceKey, culture) ?? throw new InvalidOperationException($"Missing resource '{resourceKey}'.");

    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        var timeoutAt = DateTime.UtcNow.AddSeconds(5);

        while (!condition())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (DateTime.UtcNow >= timeoutAt)
                throw new TimeoutException("The expected user-administration state was not reached.");

            await Task.Delay(10, cancellationToken);
        }
    }

    private sealed class TestContext
    {
        private CultureInfo _culture = German;

        internal TestContext()
        {
            Lifetime.SetupGet(service => service.ApplicationStopping).Returns(CancellationToken.None);
            Application.SetupGet(application => application.PersistenceOperationState).Returns((IPersistenceOperationState?)null);
            Application.SetupGet(application => application.UserAdministration).Returns(Administration.Object);
            CultureService.SetupGet(service => service.CurrentCulture).Returns(() => _culture);

            Administration.Setup(service => service.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([new UserAdministrationSummary(2, @"DOMAIN\current", "Current", string.Empty, "User", "CUR", true, true, string.Empty, string.Empty, "200", "S-1-5-21-2000", [1, 2, 3, 2])]);

            ViewModel = new UserAdministrationViewModel(Application.Object, Lifetime.Object, CultureService.Object);
        }

        internal Mock<IUserAdministrationService> Administration { get; } = new(MockBehavior.Strict);
        internal Mock<IApplication> Application { get; } = new(MockBehavior.Strict);
        internal Mock<IApplicationCultureService> CultureService { get; } = new();
        internal Mock<ILifetimeService> Lifetime { get; } = new(MockBehavior.Strict);

        internal UserAdministrationViewModel ViewModel { get; }

        internal void ChangeCulture(CultureInfo culture)
        {
            var previousCulture = _culture;
            _culture = culture;

            CultureService.Raise(service => service.CultureChanged += null, new ApplicationCultureChangedEventArgs(previousCulture, culture));
        }

        internal void VerifyNoAdministrationChanges()
        {
            Administration.Verify(service => service.GetAllAsync(It.IsAny<CancellationToken>()), Times.Once);

            Administration.Verify(service => service.CreateAsync(It.IsAny<UserAdministrationCreateRequest>(), It.IsAny<CancellationToken>()), Times.Never);

            Administration.Verify(service => service.UpdateAsync(It.IsAny<UserAdministrationUpdateRequest>(), It.IsAny<CancellationToken>()), Times.Never);

            Administration.Verify(service => service.DeleteAsync(It.IsAny<UserAdministrationDeleteRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        internal Task WaitUntilLoadedAsync(CancellationToken cancellationToken) => WaitUntilAsync(() => !ViewModel.IsBusy, cancellationToken);
    }
}