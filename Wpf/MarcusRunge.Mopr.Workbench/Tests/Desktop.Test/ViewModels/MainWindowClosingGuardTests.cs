using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Modules.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Administration.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Core.Events;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Models;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.ViewModels;
using Moq;
using Prism.Dialogs;
using Prism.Events;
using Prism.Navigation.Regions;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;

namespace MarcusRunge.Mopr.Workbench.Test.ViewModels
{
    public sealed class MainWindowClosingGuardTests
    {
        [Fact]
        public void GlobalLocalizedStatus_CultureChanges_ReprojectsWithoutReloadingReviewWorkspace()
        {
            var context = new TestContext(hasUnsavedChanges: false);
            var english = System.Globalization.CultureInfo.GetCultureInfo("en-US");
            var german = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
            System.Globalization.CultureInfo currentCulture = english;
            context.ApplicationCultureService.SetupGet(service => service.CurrentCulture).Returns(() => currentCulture);
            var statusEvent = context.EventAggregator.GetEvent<GlobalModuleLocalizedStatusChangedEvent>();
            const string key = "ImagingStudyService_ScanCompletedProgress";
            var resourceManager = MarcusRunge.Mopr.Workbench.Services.Core.Properties.Resources.ResourceManager;

            statusEvent.Publish(new GlobalModuleLocalizedStatus(resourceManager, key));
            Assert.Equal(resourceManager.GetString(key, english), context.ViewModel.GlobalStatusText);

            currentCulture = german;
            context.ApplicationCultureService.Raise(service => service.CultureChanged += null, new MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models.ApplicationCultureChangedEventArgs(english, german));
            Assert.Equal(resourceManager.GetString(key, german), context.ViewModel.GlobalStatusText);

            currentCulture = english;
            context.ApplicationCultureService.Raise(service => service.CultureChanged += null, new MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models.ApplicationCultureChangedEventArgs(german, english));
            Assert.Equal(resourceManager.GetString(key, english), context.ViewModel.GlobalStatusText);
            context.ReviewWorkspaceService.Verify(service => service.LoadForCurrentUserAsync(It.IsAny<CancellationToken>()), Times.Never);
            context.ViewModel.Destroy();
        }

        [Fact]
        public async Task GlobalProgress_DestroyDuringDelay_ShouldNeverShowProgress()
        {
            var context = new TestContext(hasUnsavedChanges: false);
            var progressEvent = context.EventAggregator.GetEvent<GlobalOperationProgressChangedEvent>();
            Guid operationId = Guid.NewGuid();

            progressEvent.Publish(new GlobalOperationProgress(operationId, true, 0, 0));
            Assert.False(context.ViewModel.HasGlobalProgress);
            context.ViewModel.Destroy();
            await Task.Delay(400, Xunit.TestContext.Current.CancellationToken);

            Assert.False(context.ViewModel.HasGlobalProgress);
            progressEvent.Publish(new GlobalOperationProgress(operationId, true, 5, 10));
            Assert.False(context.ViewModel.HasGlobalProgress);
        }

        [Fact]
        public async Task GlobalProgress_DestroyWhileVisible_ShouldHideAndIgnoreLaterEvents()
        {
            var context = new TestContext(hasUnsavedChanges: false);
            var progressEvent = context.EventAggregator.GetEvent<GlobalOperationProgressChangedEvent>();
            Guid operationId = Guid.NewGuid();

            progressEvent.Publish(new GlobalOperationProgress(operationId, true, 1, 4));
            await Task.Delay(450, Xunit.TestContext.Current.CancellationToken);
            Assert.True(context.ViewModel.HasGlobalProgress);

            context.ViewModel.Destroy();
            Assert.False(context.ViewModel.HasGlobalProgress);
            progressEvent.Publish(new GlobalOperationProgress(Guid.NewGuid(), true, 0, 0));
            await Task.Delay(400, Xunit.TestContext.Current.CancellationToken);
            Assert.False(context.ViewModel.HasGlobalProgress);
        }

        [Fact]
        public async Task GlobalProgress_CompletedBeforeDelay_ShouldNeverBecomeVisible()
        {
            var context = new TestContext(hasUnsavedChanges: false);
            var progressEvent = context.EventAggregator.GetEvent<GlobalOperationProgressChangedEvent>();
            Guid operationId = Guid.NewGuid();

            progressEvent.Publish(new GlobalOperationProgress(operationId, true, 0, 0));
            Assert.False(context.ViewModel.HasGlobalProgress);
            progressEvent.Publish(new GlobalOperationProgress(operationId, false, 0, 0));
            await Task.Delay(400, Xunit.TestContext.Current.CancellationToken);

            Assert.False(context.ViewModel.HasGlobalProgress);
            context.ViewModel.Destroy();
        }

        [Fact]
        public async Task GlobalProgress_LongOperation_ShouldAppearAndHideOnCompletion()
        {
            var context = new TestContext(hasUnsavedChanges: false);
            var progressEvent = context.EventAggregator.GetEvent<GlobalOperationProgressChangedEvent>();
            Guid operationId = Guid.NewGuid();

            progressEvent.Publish(new GlobalOperationProgress(operationId, true, 3, 12));
            Assert.False(context.ViewModel.HasGlobalProgress);
            Assert.False(context.ViewModel.IsGlobalProgressIndeterminate);
            Assert.Equal(25d, context.ViewModel.GlobalProgressPercentage);
            await Task.Delay(450, Xunit.TestContext.Current.CancellationToken);

            Assert.True(context.ViewModel.HasGlobalProgress);
            progressEvent.Publish(new GlobalOperationProgress(operationId, false, 0, 0));
            Assert.False(context.ViewModel.HasGlobalProgress);
            context.ViewModel.Destroy();
        }

        [Fact]
        public async Task GlobalProgress_StaleCompletion_ShouldNotStopNewOperation()
        {
            var context = new TestContext(hasUnsavedChanges: false);
            var progressEvent = context.EventAggregator.GetEvent<GlobalOperationProgressChangedEvent>();
            Guid firstId = Guid.NewGuid();
            Guid secondId = Guid.NewGuid();

            progressEvent.Publish(new GlobalOperationProgress(firstId, true, 0, 0));
            progressEvent.Publish(new GlobalOperationProgress(secondId, true, 0, 0));
            progressEvent.Publish(new GlobalOperationProgress(firstId, false, 0, 0));
            await Task.Delay(450, Xunit.TestContext.Current.CancellationToken);

            Assert.True(context.ViewModel.HasGlobalProgress);
            Assert.True(context.ViewModel.IsGlobalProgressIndeterminate);
            progressEvent.Publish(new GlobalOperationProgress(secondId, false, 0, 0));
            Assert.False(context.ViewModel.HasGlobalProgress);
            context.ViewModel.Destroy();
        }

        [Fact]
        public void GlobalStatusChangedEvent_Should_Update_And_Clear_Shell_Status_And_Unsubscribe_On_Destroy()
        {
            var context = new TestContext(hasUnsavedChanges: false);
            var statusEvent = context.EventAggregator.GetEvent<GlobalStatusChangedEvent>();

            statusEvent.Publish("Scan abgeschlossen");

            Assert.Equal("Scan abgeschlossen", context.ViewModel.GlobalStatusText);
            Assert.True(context.ViewModel.HasGlobalStatusText);

            statusEvent.Publish(string.Empty);
            Assert.False(context.ViewModel.HasGlobalStatusText);

            context.ViewModel.Destroy();
            statusEvent.Publish("Ignored after shell teardown");
            Assert.Empty(context.ViewModel.GlobalStatusText);
        }

        [Fact]
        public async Task CanCloseWindowAsync_Should_Close_Clean_Session_Without_Dialog()
        {
            var context = new TestContext(hasUnsavedChanges: false);

            bool result = await context.ViewModel.CanCloseWindowAsync(Xunit.TestContext.Current.CancellationToken);

            Assert.True(result);
            context.DialogService.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task CanCloseWindowAsync_Should_Save_And_Close_When_No_Changes_Remain()
        {
            var context = new TestContext(hasUnsavedChanges: true);
            context.ImagingSessionService.SetupSequence(service => service.HasUnsavedChanges).Returns(true).Returns(false);
            context.ImagingSessionApplicationService.Setup(service => service.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new ImagingSessionSaveResult(1, 1));
            context.ConfigureDecision(UnsavedChangesDecision.Save);

            bool result = await context.ViewModel.CanCloseWindowAsync(Xunit.TestContext.Current.CancellationToken);

            Assert.True(result);
            context.ImagingSessionApplicationService.Verify(service => service.SaveAsync(Xunit.TestContext.Current.CancellationToken), Times.Once);
        }

        [Fact]
        public async Task CanCloseWindowAsync_Should_Keep_Window_Open_When_Newer_Changes_Remain()
        {
            var context = new TestContext(hasUnsavedChanges: true);
            context.ImagingSessionService.SetupGet(service => service.HasUnsavedChanges).Returns(true);
            context.ImagingSessionApplicationService.Setup(service => service.SaveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new ImagingSessionSaveResult(1, 0));
            context.ConfigureDecision(UnsavedChangesDecision.Save);

            bool result = await context.ViewModel.CanCloseWindowAsync(Xunit.TestContext.Current.CancellationToken);

            Assert.False(result);
        }

        [Fact]
        public async Task CanCloseWindowAsync_Should_Discard_And_Close()
        {
            var context = new TestContext(hasUnsavedChanges: true);
            context.ConfigureDecision(UnsavedChangesDecision.Discard);

            bool result = await context.ViewModel.CanCloseWindowAsync(Xunit.TestContext.Current.CancellationToken);

            Assert.True(result);
            context.ImagingSessionService.Verify(service => service.DiscardChangesAndClear(), Times.Once);
        }

        [Fact]
        public async Task CanCloseWindowAsync_Should_Keep_Window_Open_When_User_Cancels()
        {
            var context = new TestContext(hasUnsavedChanges: true);
            context.ConfigureDecision(UnsavedChangesDecision.Cancel);

            bool result = await context.ViewModel.CanCloseWindowAsync(Xunit.TestContext.Current.CancellationToken);

            Assert.False(result);
            context.ImagingSessionService.Verify(service => service.DiscardChangesAndClear(), Times.Never);
        }

        [Fact]
        public async Task CanCloseWindowAsync_Should_Report_Save_Error_And_Keep_Window_Open()
        {
            var context = new TestContext(hasUnsavedChanges: true);
            var exception = new InvalidOperationException("Save failed.");
            context.ImagingSessionApplicationService.Setup(service => service.SaveAsync(It.IsAny<CancellationToken>())).ThrowsAsync(exception);
            context.Application.Setup(service => service.ReportException(exception));
            context.ConfigureDecision(UnsavedChangesDecision.Save);

            bool result = await context.ViewModel.CanCloseWindowAsync(Xunit.TestContext.Current.CancellationToken);

            Assert.False(result);
            context.Application.Verify(service => service.ReportException(exception), Times.Once);
        }

        [Fact]
        public async Task CanCloseWindowAsync_Should_Keep_Window_Open_When_Save_Is_Canceled()
        {
            var context = new TestContext(hasUnsavedChanges: true);
            using var cancellationTokenSource = new CancellationTokenSource();

            context.ImagingSessionApplicationService.Setup(service => service.SaveAsync(It.IsAny<CancellationToken>())).Returns<CancellationToken>(async cancellationToken =>
            {
                cancellationTokenSource.Cancel();
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return new ImagingSessionSaveResult(0, 0);
            });

            context.ConfigureDecision(UnsavedChangesDecision.Save);

            bool result = await context.ViewModel.CanCloseWindowAsync(cancellationTokenSource.Token);

            Assert.False(result);

            context.ImagingSessionService.Verify(service => service.DiscardChangesAndClear(), Times.Never);

            context.Application.Verify(service => service.ReportException(It.IsAny<Exception>()), Times.Never);
        }

        private sealed class TestContext
        {
            internal TestContext(bool hasUnsavedChanges)
            {
                Application.SetupGet(service => service.ImagingSession).Returns(ImagingSessionApplicationService.Object);
                Core.SetupGet(service => service.ImagingService).Returns(ImagingService.Object);
                ImagingService.SetupGet(service => service.ImagingSessionService).Returns(ImagingSessionService.Object);
                ImagingSessionService.SetupGet(service => service.HasUnsavedChanges).Returns(hasUnsavedChanges);
                LifetimeService.SetupGet(service => service.ApplicationStopping).Returns(CancellationToken.None);
                Review.SetupGet(value => value.ReviewService).Returns(ReviewService.Object);
                Review.SetupGet(value => value.WorkspaceService).Returns(ReviewWorkspaceService.Object);
                ReviewWorkspaceService.Setup(value => value.LoadForCurrentUserAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new MarcusRunge.Mopr.Workbench.Contracts.Models.Review.ReviewWorkspace());
                ApplicationCultureService.SetupGet(service => service.CurrentCulture).Returns(System.Globalization.CultureInfo.GetCultureInfo("en-US"));
                ApplicationCultureService.SetupGet(service => service.SupportedCultures).Returns(Contracts.Application.Localization.ApplicationCultures.Supported);
                ViewModel = new MainWindowViewModel(Application.Object, ApplicationCultureService.Object, Core.Object, LifetimeService.Object, AdministrativeAuthorizationService.Object, RegionManager.Object, DialogService.Object, EventAggregator, Review.Object, ReviewWindowService.Object);
            }

            internal Mock<IAdministrativeAuthorizationService> AdministrativeAuthorizationService { get; } = new();
            internal Mock<IApplication> Application { get; } = new();
            internal Mock<IApplicationCultureService> ApplicationCultureService { get; } = new();
            internal Mock<ICore> Core { get; } = new();
            internal Mock<IDialogService> DialogService { get; } = new();
            internal Mock<IImagingService> ImagingService { get; } = new();
            internal Mock<IImagingSessionApplicationService> ImagingSessionApplicationService { get; } = new();
            internal Mock<IImagingSessionService> ImagingSessionService { get; } = new();
            internal Mock<ILifetimeService> LifetimeService { get; } = new();
            internal Mock<IRegionManager> RegionManager { get; } = new();
            internal Mock<IReview> Review { get; } = new();
            internal Mock<IReviewService> ReviewService { get; } = new();
            internal Mock<IReviewWindowService> ReviewWindowService { get; } = new();
            internal Mock<IReviewWorkspaceService> ReviewWorkspaceService { get; } = new();
            internal EventAggregator EventAggregator { get; } = new();
            internal MainWindowViewModel ViewModel { get; }

            internal void ConfigureDecision(UnsavedChangesDecision decision)
            {
                DialogService.Setup(service => service.ShowDialog("UnsavedChangesDialogView", It.IsAny<IDialogParameters>(), It.IsAny<DialogCallback>())).Callback<string, IDialogParameters, DialogCallback>((_, _, callback) =>
                {
                    var parameters = new DialogParameters { { UnsavedChangesDialogViewModel.DecisionParameterName, decision } };
                    var result = new Mock<IDialogResult>();
                    result.SetupGet(value => value.Parameters).Returns(parameters);
                    result.SetupGet(value => value.Result).Returns(decision == UnsavedChangesDecision.Cancel ? ButtonResult.Cancel : ButtonResult.OK);
                    callback.Invoke(result.Object).GetAwaiter().GetResult();
                });
            }
        }
    }
}