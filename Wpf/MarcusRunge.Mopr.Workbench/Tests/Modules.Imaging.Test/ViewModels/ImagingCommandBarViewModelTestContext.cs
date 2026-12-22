using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Studies;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts.Imaging;
using Moq;
using ApplicationDialogService = MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Dialog.IDialogService;
using ApplicationFileDialogService = MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Dialog.IFileDialogService;
using PrismDialogService = Prism.Dialogs.IDialogService;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    internal sealed class ImagingCommandBarViewModelTestContext
    {
        public ImagingCommandBarViewModelTestContext(bool hasOpenStudy = false, bool hasUnsavedChanges = false)
        {
            Application.SetupGet(value => value.PersistenceOperationState).Returns((IPersistenceOperationState?)null);
            Application.SetupGet(value => value.DialogService).Returns(ApplicationDialogService.Object);
            Application.SetupGet(value => value.StudiesService).Returns(StudiesService.Object);
            Application.SetupGet(value => value.ImagingSession).Returns(ImagingSessionApplicationService.Object);
            ApplicationDialogService.SetupGet(value => value.FileDialogService).Returns(FileDialogService.Object);
            Core.SetupGet(value => value.ImagingService).Returns(ImagingService.Object);
            ImagingService.SetupGet(value => value.ImagingLayoutService).Returns(ImagingLayoutService.Object);
            ImagingService.SetupGet(value => value.ImagingSessionService).Returns(ImagingSessionService.Object);
            ImagingService.SetupGet(value => value.ImagingStudyService).Returns(ImagingStudyService.Object);
            ImagingService.SetupGet(value => value.ImagingToolService).Returns(ImagingToolService.Object);
            ImagingService.SetupGet(value => value.ImagingViewportService).Returns(ImagingViewportService.Object);
            ImagingService.SetupGet(value => value.ImagingViewportSelectionService).Returns(ImagingViewportSelectionService.Object);
            ImagingService.SetupGet(value => value.ImagingWindowLevelService).Returns(ImagingWindowLevelService.Object);
            ImagingLayoutService.SetupGet(value => value.CurrentLayout).Returns(ImagingLayout.Single);
            ImagingSessionService.SetupGet(value => value.HasOpenStudy).Returns(hasOpenStudy);
            ImagingSessionService.SetupGet(value => value.HasUnsavedChanges).Returns(hasUnsavedChanges);
            ImagingToolService.SetupGet(value => value.ActiveTool).Returns(ImagingTool.None);
            StudiesService.SetupGet(value => value.ImportedSeriesLoader).Returns(ImportedSeriesLoader.Object);
            ViewportSynchronizationService.Setup(value => value.GetGroups()).Returns([]);
            EventAggregator = new EventAggregator();
            ViewportSynchronizationSettings = new ViewportSynchronizationSettingsViewModel(Core.Object, ViewportSynchronizationService.Object);
            MeasurementTypeSelectionService = new ImagingMeasurementTypeSelectionService();
            ViewModel = new ImagingCommandBarViewModel(Core.Object, Application.Object, DialogService.Object, EventAggregator, ViewportSynchronizationSettings, MeasurementTypeSelectionService, CultureService.Object);
        }

        public Mock<IApplicationCultureService> CultureService { get; } = new();
        public Mock<IApplication> Application { get; } = new();
        public Mock<ApplicationDialogService> ApplicationDialogService { get; } = new();
        public EventAggregator EventAggregator { get; private set; } = null!;
        public Mock<ICore> Core { get; } = new();
        public Mock<PrismDialogService> DialogService { get; } = new();
        public Mock<ApplicationFileDialogService> FileDialogService { get; } = new();
        public Mock<IImagingLayoutService> ImagingLayoutService { get; } = new();
        public Mock<IImagingSessionApplicationService> ImagingSessionApplicationService { get; } = new();
        public Mock<IImagingService> ImagingService { get; } = new();
        public Mock<IImagingSessionService> ImagingSessionService { get; } = new();
        public Mock<IImagingStudyService> ImagingStudyService { get; } = new();
        public Mock<IImagingToolService> ImagingToolService { get; } = new();
        public Mock<IImagingViewportService> ImagingViewportService { get; } = new();
        public ImagingMeasurementTypeSelectionService MeasurementTypeSelectionService { get; }
        public Mock<IImagingViewportSelectionService> ImagingViewportSelectionService { get; } = new();
        public Mock<IImagingWindowLevelService> ImagingWindowLevelService { get; } = new();
        public Mock<IImportedSeriesLoadService> ImportedSeriesLoader { get; } = new();
        public Mock<IStudiesService> StudiesService { get; } = new();
        public Mock<IViewportSynchronizationService> ViewportSynchronizationService { get; } = new();
        public ViewportSynchronizationSettingsViewModel ViewportSynchronizationSettings { get; }
        public ImagingCommandBarViewModel ViewModel { get; }

        public static Mock<IDialogResult> CreateDialogResult(IDialogParameters parameters, ButtonResult result = ButtonResult.OK)
        {
            var dialogResult = new Mock<IDialogResult>();
            dialogResult.SetupGet(value => value.Parameters).Returns(parameters);
            dialogResult.SetupGet(value => value.Result).Returns(result);
            return dialogResult;
        }
    }
}


