using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using MarcusRunge.Mopr.Workbench.Modules.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.Studies;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Entities;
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
            IImagingStudyService studyService = imaging.ImagingStudyService ?? throw new InvalidOperationException("The imaging study service is not available.");
            var selectionService = imaging.ImagingSelectionService ?? throw new InvalidOperationException("The imaging selection service is not available.");
            IStudyRepository studyRepository = _persistence.Study ?? throw new InvalidOperationException("The study repository is not available.");
            ISeriesRepository seriesRepository = _persistence.Series ?? throw new InvalidOperationException("The series repository is not available.");
            var loader = _application.StudiesService?.ImportedSeriesLoader ?? throw new InvalidOperationException("The imported-series loader is not available.");

            Study? persistedStudy = await studyRepository.GetByStudyInstanceUidAsync(subject.StudyInstanceUid, cancellationToken);
            if (persistedStudy is null) return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_SeriesNotFound);

            IList<Series> persistedSeries = await seriesRepository.GetByStudyIdAsync(persistedStudy.Id, cancellationToken);
            if (persistedSeries.Count == 0 || !persistedSeries.Any(value => string.Equals(value.SeriesInstanceUid, subject.SeriesInstanceUid, StringComparison.Ordinal))) return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_SeriesNotFound);

            HashSet<string?> loadedSeriesUids = GetLoadedSeriesUids(studyService);
            bool completeImportLoaded = string.Equals(studyService.CurrentStudy?.Id, subject.StudyInstanceUid, StringComparison.Ordinal) && persistedSeries.All(value => !string.IsNullOrWhiteSpace(value.SeriesInstanceUid) && loadedSeriesUids.Contains(value.SeriesInstanceUid));

            if (!completeImportLoaded)
            {
                if (imaging.ImagingSessionService?.HasUnsavedChanges == true) return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_UnsavedChanges);

                // Validate every persisted series before replacing the current imaging study. This keeps the operation atomic and prevents a misleading partial import from becoming visible.
                var requests = new List<ImagingSeriesLoadRequest>(persistedSeries.Count);
                var technicalErrors = new List<string>();
                foreach (Series series in persistedSeries.OrderBy(value => value.SeriesNumber).ThenBy(value => value.Id))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (string.IsNullOrWhiteSpace(series.SeriesInstanceUid))
                    {
                        technicalErrors.Add($"Series {series.Id} has no SeriesInstanceUid.");
                        continue;
                    }

                    ImportedSeriesLoadResult result = await loader.ResolveAsync(new ImportedSeriesLoadRequest(series.Id, series.SeriesInstanceUid), cancellationToken);
                    if (!result.IsSuccessful || result.Files.Count == 0 || !string.Equals(result.StudyInstanceUid, subject.StudyInstanceUid, StringComparison.Ordinal))
                    {
                        technicalErrors.AddRange(result.TechnicalErrors);
                        if (result.TechnicalErrors.Count == 0) technicalErrors.Add($"Series {series.SeriesInstanceUid} could not be resolved completely.");
                        continue;
                    }

                    requests.Add(new ImagingSeriesLoadRequest(series.SeriesInstanceUid, result.Files));
                }

                if (technicalErrors.Count > 0 || requests.Count != persistedSeries.Count) return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_SeriesIncomplete, string.Join(Environment.NewLine, technicalErrors));

                await studyService.LoadStudyFromSeriesAsync(subject.StudyInstanceUid, requests, null, cancellationToken);
            }

            SeriesInfo? targetSeries = FindLoadedSeries(studyService, subject.SeriesInstanceUid);
            if (targetSeries is null) return ReviewSubjectNavigationResult.Failure(Resources.ReviewNavigation_SeriesLoadFailed);

            selectionService.SelectSeries(targetSeries);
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

        private static SeriesInfo? FindLoadedSeries(IImagingStudyService studyService, string seriesInstanceUid) => studyService.CurrentSeries.FirstOrDefault(value => studyService.GetDicomMetadataForSeries(value.Id).Any(metadata => string.Equals(metadata.SeriesInstanceUid, seriesInstanceUid, StringComparison.Ordinal)));

        private static HashSet<string?> GetLoadedSeriesUids(IImagingStudyService studyService) => [.. studyService.CurrentSeries.SelectMany(value => studyService.GetDicomMetadataForSeries(value.Id)).Select(value => value.SeriesInstanceUid).Where(value => !string.IsNullOrWhiteSpace(value))];
    }
}
