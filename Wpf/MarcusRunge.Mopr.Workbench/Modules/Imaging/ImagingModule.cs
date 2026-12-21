using MarcusRunge.Mopr.Workbench.Core;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Views;
using MarcusRunge.Mopr.Workbench.Modules.Review.Contracts;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging
{
    /// <summary>
    /// Registers the MOPR imaging workbench and its contained views.
    /// </summary>
    public sealed class ImagingModule(IRegionManager regionManager) : IModule
    {
        private readonly IRegionManager _regionManager = regionManager ?? throw new ArgumentNullException(nameof(regionManager));

        /// <inheritdoc/>
        public void OnInitialized(IContainerProvider containerProvider)
        {
            // Child views remain registered with their dedicated regions. These
            // regions are created when the navigated ImagingWorkbenchView loads.
            _regionManager.RegisterViewWithRegion(RegionNames.ImagingCommandBarRegion, typeof(ImagingCommandBarView));
            _regionManager.RegisterViewWithRegion(RegionNames.PropertiesRegion, typeof(PropertiesPanelView));
            _regionManager.RegisterViewWithRegion(RegionNames.SeriesRegion, typeof(SeriesPanelView));
            _regionManager.RegisterViewWithRegion(RegionNames.ViewerRegion, typeof(ImageViewerView));
        }

        /// <inheritdoc/>
        public void RegisterTypes(IContainerRegistry containerRegistry)
        {
            containerRegistry.RegisterSingleton<IImagingMeasurementContext, ImagingMeasurementContext>();
            containerRegistry.RegisterSingleton<IReviewSubjectNavigationService, ReviewSubjectNavigationService>();
            containerRegistry.RegisterSingleton<IImagingMeasurementTypeSelectionService, ImagingMeasurementTypeSelectionService>();
            containerRegistry.RegisterSingleton<IImagingMeasurementChangeService, ImagingMeasurementChangeService>();
            containerRegistry.RegisterSingleton<IImagingMeasurementSessionStore, ImagingMeasurementSessionStore>();
            containerRegistry.RegisterSingleton<IImagingMeasurementInstanceResolver, ImagingMeasurementInstanceResolver>();
            containerRegistry.RegisterSingleton<IImagingMeasurementHydrationService, ImagingMeasurementHydrationService>();
            containerRegistry.RegisterSingleton<IViewportSynchronizationService, ViewportSynchronizationService>();
            containerRegistry.RegisterSingleton<ViewportSynchronizationSettingsViewModel>();
            containerRegistry.RegisterSingleton<IViewportSliceSynchronizationCompatibilityService, ViewportSliceSynchronizationCompatibilityService>();
            containerRegistry.RegisterDialog<UnsavedChangesDialogView, UnsavedChangesDialogViewModel>();
            containerRegistry.RegisterDialog<AnnotationEditorDialogView, AnnotationEditorDialogViewModel>();
            containerRegistry.RegisterDialog<ReviewCreateDialogView, ReviewCreateDialogViewModel>();
            containerRegistry.RegisterDialog<ReviewMeasurementSaveDialogView, ReviewMeasurementSaveDialogViewModel>();
            containerRegistry.RegisterForNavigation<ImageViewerView>();
            containerRegistry.RegisterForNavigation<ImagingCommandBarView>();
            containerRegistry.RegisterForNavigation<ImagingWorkbenchView>(NavigationNames.Imaging);
            containerRegistry.RegisterForNavigation<PropertiesPanelView>();
            containerRegistry.RegisterForNavigation<SeriesPanelView>();
        }
    }
}