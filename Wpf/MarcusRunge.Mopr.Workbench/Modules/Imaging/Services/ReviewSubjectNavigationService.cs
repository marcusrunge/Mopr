using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Modules.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.Studies;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Services
{
    public sealed class ReviewSubjectNavigationService(ICore core, IApplication application, IPersistence persistence, IImagingMeasurementContext measurementContext) : IReviewSubjectNavigationService
    {
        private readonly IApplication _application = application ?? throw new ArgumentNullException(nameof(application));
        private readonly ICore _core = core ?? throw new ArgumentNullException(nameof(core));
        private readonly IImagingMeasurementContext _measurementContext = measurementContext ?? throw new ArgumentNullException(nameof(measurementContext));
        private readonly IPersistence _persistence = persistence ?? throw new ArgumentNullException(nameof(persistence));

        public async Task<ReviewSubjectNavigationResult> NavigateAsync(ReviewSubjectReference subject, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(subject);
            cancellationToken.ThrowIfCancellationRequested();
            var imaging = _core.ImagingService ?? throw new InvalidOperationException("The imaging service is not available.");
            var studyService = imaging.ImagingStudyService ?? throw new InvalidOperationException("The imaging study service is not available.");
            var selectionService = imaging.ImagingSelectionService ?? throw new InvalidOperationException("The imaging selection service is not available.");

            SeriesInfo? series = FindLoadedSeries(studyService, subject.SeriesInstanceUid);
            if (series is null)
            {
                if (imaging.ImagingSessionService?.HasUnsavedChanges == true) return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_UnsavedChanges);
                var seriesRepository = _persistence.Series ?? throw new InvalidOperationException("The series repository is not available.");
                var loader = _application.StudiesService?.ImportedSeriesLoader ?? throw new InvalidOperationException("The imported-series loader is not available.");
                var persistedSeries = await seriesRepository.GetBySeriesInstanceUidAsync(subject.SeriesInstanceUid, cancellationToken);
                if (persistedSeries is null) return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_SeriesNotFound);
                ImportedSeriesLoadResult loadResult = await loader.ResolveAsync(new ImportedSeriesLoadRequest(persistedSeries.Id, subject.SeriesInstanceUid), cancellationToken);
                if (!loadResult.IsSuccessful || loadResult.Files.Count == 0 || !string.Equals(loadResult.StudyInstanceUid, subject.StudyInstanceUid, StringComparison.Ordinal)) return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_SeriesIncomplete, string.Join(Environment.NewLine, loadResult.TechnicalErrors));
                await studyService.LoadStudyFromFilesAsync(subject.StudyInstanceUid, subject.SeriesInstanceUid, loadResult.Files, null, cancellationToken);
                series = FindLoadedSeries(studyService, subject.SeriesInstanceUid);
            }

            if (series is null) return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_SeriesLoadFailed);
            selectionService.SelectSeries(series);
            for (int attempt = 0; attempt < 80; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_measurementContext.TryNavigateToMeasurement(subject.SeriesInstanceUid, subject.SopInstanceUid, subject.FrameIndex, subject.SubjectEntityId))
                {
                    await Application.Current.Dispatcher.InvokeAsync(() => Application.Current.MainWindow?.Activate());
                    return ReviewSubjectNavigationResult.Success();
                }
                await Task.Delay(50, cancellationToken);
            }
            return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_SubjectUnavailable);
        }

        private static SeriesInfo? FindLoadedSeries(MarcusRunge.Mopr.Workbench.Services.Core.Contracts.Imaging.IImagingStudyService studyService, string seriesInstanceUid) => studyService.CurrentSeries.FirstOrDefault(value => studyService.GetDicomMetadataForSeries(value.Id).Any(metadata => string.Equals(metadata.SeriesInstanceUid, seriesInstanceUid, StringComparison.Ordinal)));
    }
}
