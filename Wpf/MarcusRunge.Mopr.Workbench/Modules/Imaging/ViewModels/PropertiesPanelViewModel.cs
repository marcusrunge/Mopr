using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Localization.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Lifetime.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Application.Models.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Core;
using MarcusRunge.Mopr.Workbench.Core.Mvvm;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using MarcusRunge.Mopr.Workbench.Modules.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed class PropertiesPanelViewModel : ViewModelBase
    {
        private const string AnnotationEditorDialogName = "AnnotationEditorDialogView";
        private const string ReviewCreateDialogName = "ReviewCreateDialogView";
        private const string ReviewMeasurementSaveDialogName = "ReviewMeasurementSaveDialogView";
        private readonly ICore _core;
        private readonly IDialogService _dialogService;
        private readonly IPatientCoordinateService _patientCoordinateService;
        private readonly IImagingMeasurementContext _measurementContext;
        private readonly IReviewService _reviewService;
        private readonly IImagingSessionApplicationService _imagingSessionApplicationService;
        private readonly IImagingSessionChangeTracker _changeTracker;
        private readonly IReviewWindowService _reviewWindowService;
        private readonly CancellationToken _applicationStopping;
        private int _currentSlice = 1;
        private DelegateCommand<IList?>? _deleteSelectedMeasurementsCommand;
        private DelegateCommand? _createReviewCommand, _editAnnotationCommand, _openReviewCenterCommand, _refreshReviewsCommand;
        private IReadOnlyList<ReviewThread> _selectedMeasurementReviews = [];
        private string _reviewErrorMessage = string.Empty;
        private bool _isReviewBusy;
        private PropertyItemViewModel? _ellipseAverageProperty, _ellipseMajorAxisProperty, _ellipseMaximumProperty, _ellipseMinimumProperty, _ellipseMinorAxisProperty, _ellipseOrientationProperty, _ellipsePixelCountProperty;
        private PropertyItemViewModel? _freehandAreaProperty, _freehandAverageProperty, _freehandMaximumProperty, _freehandMinimumProperty, _freehandPerimeterProperty, _freehandPixelCountProperty;
        private PropertyItemViewModel? _minimumDiameterProperty, _maximumDiameterProperty, _meanDiameterProperty, _equivalentCircularDiameterProperty;
        private ViewportMeasurementViewModel? _observedSelectedMeasurement;
        private PropertyItemViewModel? _polygonAreaProperty, _polygonAverageProperty, _polygonMaximumProperty, _polygonMinimumProperty, _polygonPerimeterProperty, _polygonPixelCountProperty;
        private PropertyItemViewModel? _rectangleAverageProperty;
        private PropertyItemViewModel? _rectangleHeightProperty;
        private PropertyItemViewModel? _rectangleImagePositionXProperty;
        private PropertyItemViewModel? _rectangleImagePositionYProperty;
        private PropertyItemViewModel? _rectangleMaximumProperty;
        private PropertyItemViewModel? _rectangleMinimumProperty;
        private PropertyItemViewModel? _rectangleOrientationProperty;
        private PropertyItemViewModel? _rectanglePixelCountProperty;
        private PropertyItemViewModel? _rectangleWidthProperty;
        private readonly IApplicationCultureService _cultureService;
        private SeriesInfo? _selectedSeries;
        private StudyInfo? _selectedStudy;
        private int _selectedTabIndex;

        public PropertiesPanelViewModel(ICore core, IImagingMeasurementContext measurementContext, IDialogService dialogService, IReview review, IReviewWindowService reviewWindowService, ILifetimeService lifetimeService, IDicom dicom, IApplicationCultureService cultureService, IApplication application)
        {
            _core = core ?? throw new ArgumentNullException(nameof(core));
            _imagingSessionApplicationService = application?.ImagingSession ?? throw new InvalidOperationException("The imaging session application service is not available.");
            _changeTracker = _core.ImagingService?.ImagingSessionChangeTracker ?? throw new InvalidOperationException("The imaging session change tracker is not available.");
            _cultureService = cultureService ?? throw new ArgumentNullException(nameof(cultureService));
            _cultureService.CultureChanged += OnCultureChanged;
            _measurementContext = measurementContext;
            _patientCoordinateService = dicom?.PatientCoordinateService ?? throw new InvalidOperationException("The DICOM patient-coordinate service is not available.");
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
            _reviewService = review?.ReviewService ?? throw new InvalidOperationException("The review service is not available.");
            _reviewWindowService = reviewWindowService ?? throw new ArgumentNullException(nameof(reviewWindowService));
            _applicationStopping = (lifetimeService ?? throw new ArgumentNullException(nameof(lifetimeService))).ApplicationStopping;

            Properties = [];
            SelectedMeasurementProperties = [];

            _core.ImagingService!.ImagingSelectionService!.SelectedSeriesChanged += OnSelectedSeriesChanged;
            _core.ImagingService!.ImagingViewportService!.StateChanged += OnViewportStateChanged;
            _measurementContext.PropertyChanged += OnMeasurementContextPropertyChanged;

            _core.ImagingService!.ImagingToolService!.ActiveToolChanged += OnActiveToolChanged;

            if (_core.ImagingService.ImagingToolService.ActiveTool == ImagingTool.Measure) ShowMeasurements();

            _currentSlice = _core.ImagingService.ImagingViewportService!.State.CurrentSlice;

            ApplySelection(_core.ImagingService!.ImagingSelectionService!.SelectedStudy, _core.ImagingService!.ImagingSelectionService!.SelectedSeries);
        }

        public ObservableCollection<ViewportMeasurementViewModel> ActiveMeasurements => _measurementContext.ActiveMeasurements;
        public IReadOnlyList<AngleMeasurementMode> AngleMeasurementModes { get; } = [AngleMeasurementMode.Inner, AngleMeasurementMode.Reflex];

        public DelegateCommand EditAnnotationCommand => _editAnnotationCommand ??= new DelegateCommand(EditSelectedAnnotation, CanEditSelectedAnnotation);

        public DelegateCommand CreateReviewCommand => _createReviewCommand ??= new DelegateCommand(CreateReview, CanCreateReview);
        public DelegateCommand OpenReviewCenterCommand => _openReviewCenterCommand ??= new DelegateCommand(() => _reviewWindowService.Show(SelectedMeasurementReviews.FirstOrDefault()?.Id));
        public DelegateCommand RefreshReviewsCommand => _refreshReviewsCommand ??= new DelegateCommand(async () => await LoadSelectedMeasurementReviewsAsync(), () => !IsReviewBusy && HasSelectedMeasurement);
        public IReadOnlyList<ReviewThread> SelectedMeasurementReviews
        { get => _selectedMeasurementReviews; private set { if (SetProperty(ref _selectedMeasurementReviews, value)) { RaisePropertyChanged(nameof(HasSelectedMeasurementReviews)); RaisePropertyChanged(nameof(OpenReviewCount));  } } }
        public bool HasSelectedMeasurementReviews => SelectedMeasurementReviews.Count > 0;
        public int OpenReviewCount => SelectedMeasurementReviews.Count(value => value.State != ReviewState.Closed);
        public string ReviewErrorMessage { get => _reviewErrorMessage; private set => SetProperty(ref _reviewErrorMessage, value); }
        public bool IsReviewBusy
        { get => _isReviewBusy; private set { if (SetProperty(ref _isReviewBusy, value)) RaiseReviewCommandStates(); } }

        public DelegateCommand<IList?> DeleteSelectedMeasurementsCommand => _deleteSelectedMeasurementsCommand ??= new DelegateCommand<IList?>(DeleteSelectedMeasurements);

        public bool HasSelectedAnnotationMeasurement => SelectedMeasurement?.MeasurementType == MeasurementType.Annotation;
        public bool HasSelectedNonAnnotationMeasurement => SelectedMeasurement is not null && SelectedMeasurement.MeasurementType != MeasurementType.Annotation;
        public bool HasSelectedAngleMeasurement => SelectedMeasurement?.MeasurementType == MeasurementType.Angle;
        public bool HasSelectedMeasurement => _measurementContext.HasSelectedMeasurement;
        public ObservableCollection<PropertyItemViewModel> Properties { get; }

        public ViewportMeasurementViewModel? SelectedMeasurement
        {
            get => _measurementContext.SelectedMeasurement;
            set
            {
                _measurementContext.SelectedMeasurement = value;
                if (value is not null) ShowMeasurements();
                RebuildSelectedMeasurementProperties();

                RaisePropertyChanged(nameof(SelectedMeasurement));
                RaisePropertyChanged(nameof(HasSelectedMeasurement));
                _ = LoadSelectedMeasurementReviewsAsync();
                RaiseReviewCommandStates();
                RaisePropertyChanged(nameof(HasSelectedAngleMeasurement));
                RaisePropertyChanged(nameof(HasSelectedAnnotationMeasurement));
                RaisePropertyChanged(nameof(HasSelectedNonAnnotationMeasurement));
                EditAnnotationCommand.RaiseCanExecuteChanged();
            }
        }

        public ObservableCollection<PropertyItemViewModel> SelectedMeasurementProperties { get; }

        public SeriesInfo? SelectedSeries
        {
            get => _selectedSeries;
            private set
            {
                if (SetProperty(ref _selectedSeries, value))
                {
                    RaisePropertyChanged(nameof(Title));
                    RaisePropertyChanged(nameof(Subtitle));
                }
            }
        }

        public StudyInfo? SelectedStudy
        {
            get => _selectedStudy;
            private set
            {
                if (SetProperty(ref _selectedStudy, value))
                {
                    RaisePropertyChanged(nameof(Title));
                    RaisePropertyChanged(nameof(Subtitle));
                }
            }
        }

        public int SelectedTabIndex
        {
            get => _selectedTabIndex;
            set
            {
                if (value is < 0 or > 1) return;
                SetProperty(ref _selectedTabIndex, value);
            }
        }

        public string Subtitle => SelectedSeries == null ? GetLocalizedResource("PropertiesPanel_Series_None") : $"{SelectedSeries.Modality} · {SelectedSeries.ImageCount} {GetLocalizedResource("PropertiesPanel_Images")}";

        public string Title => SelectedSeries == null ? GetLocalizedResource("PropertiesPanel_Propterties") : SelectedSeries.Name;

        private void OnCultureChanged(object? sender, ApplicationCultureChangedEventArgs e)
        {
            // Recreate only display descriptors from the already selected data.
            // No imaging service, measurement or session mutation is performed.
            RaisePropertyChanged(nameof(Title));
            RaisePropertyChanged(nameof(Subtitle));
            RebuildProperties();
            RebuildSelectedMeasurementProperties();
        }

        public override void Destroy()
        {
            _cultureService.CultureChanged -= OnCultureChanged;
            _core.ImagingService!.ImagingSelectionService!.SelectedSeriesChanged -= OnSelectedSeriesChanged;
            _core.ImagingService!.ImagingViewportService!.StateChanged -= OnViewportStateChanged;
            _core.ImagingService!.ImagingToolService!.ActiveToolChanged -= OnActiveToolChanged;
            _measurementContext.PropertyChanged -= OnMeasurementContextPropertyChanged;
            DetachSelectedMeasurement();

            base.Destroy();
        }

        public void ShowMeasurements()
        {
            if (SelectedTabIndex != 1) SelectedTabIndex = 1;
        }

        private string GetLocalizedResource(string key) => Resources.ResourceManager.GetString(key, _cultureService.CurrentCulture) ?? throw new InvalidOperationException($"The imaging resource '{key}' is missing.");

        private void AddDicomMetadata(DicomFileMetadata metadata)
        {
            AddSection(GetLocalizedResource("PropertiesPanel_CurrentImage"));

            AddProperty(GetLocalizedResource("PropertiesPanel_File"), Path.GetFileName(metadata.FilePath));
            AddProperty(GetLocalizedResource("PropertiesPanel_Path"), metadata.FilePath);

            if (metadata.InstanceNumber.HasValue)
            {
                AddProperty(GetLocalizedResource("PropertiesPanel_InstanceNumber"), metadata.InstanceNumber.Value.ToString());
            }

            AddProperty(GetLocalizedResource("PropertiesPanel_SOPInstanceUID"), metadata.SopInstanceUid);

            if (metadata.Rows.HasValue)
            {
                AddProperty(GetLocalizedResource("PropertiesPanel_Rows"), metadata.Rows.Value.ToString());
            }

            if (metadata.Columns.HasValue)
            {
                AddProperty(GetLocalizedResource("PropertiesPanel_Colums"), metadata.Columns.Value.ToString());
            }

            AddSection(GetLocalizedResource("PropertiesPanel_DicomSeries"));

            AddProperty(GetLocalizedResource("PropertiesPanel_Modality"), metadata.Modality);
            AddProperty(GetLocalizedResource("PropertiesPanel_StudyDescription"), metadata.StudyDescription);
            AddProperty(GetLocalizedResource("PropertiesPanel_SeriesDescription"), metadata.SeriesDescription);
            AddProperty(GetLocalizedResource("PropertiesPanel_StudyInstanceUID"), metadata.StudyInstanceUid);
            AddProperty(GetLocalizedResource("PropertiesPanel_SeriesInstanceUID"), metadata.SeriesInstanceUid);
        }

        private void AddProperty(string name, string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                value = "-";
            }

            Properties.Add(new PropertyItemViewModel(name, value, isSection: false));
        }

        private void AddSection(string title) => Properties.Add(new PropertyItemViewModel(name: title, value: string.Empty, isSection: true));

        private PropertyItemViewModel AddSelectedMeasurementProperty(string name, string value, PropertyItemLayout layout = PropertyItemLayout.Standard)
        {
            var property = new PropertyItemViewModel(name, value, layout: layout);
            SelectedMeasurementProperties.Add(property);
            return property;
        }

        private void ApplySelection(StudyInfo? study, SeriesInfo? series)
        {
            SelectedStudy = study;
            SelectedSeries = series;

            RebuildProperties();
        }

        private void AttachSelectedMeasurement()
        {
            ViewportMeasurementViewModel? selectedMeasurement = SelectedMeasurement;
            if (ReferenceEquals(_observedSelectedMeasurement, selectedMeasurement)) return;
            DetachSelectedMeasurement();
            _observedSelectedMeasurement = selectedMeasurement;
            _observedSelectedMeasurement?.PropertyChanged += OnSelectedMeasurementPropertyChanged;
        }

        private bool CanEditSelectedAnnotation() => SelectedMeasurement is { MeasurementType: MeasurementType.Annotation, IsComplete: true };

        private void EditSelectedAnnotation()
        {
            if (SelectedMeasurement is not { MeasurementType: MeasurementType.Annotation, IsComplete: true } annotation) return;
            var parameters = new DialogParameters { { AnnotationEditorDialogViewModel.TextParameterName, annotation.AnnotationText } };
            _dialogService.ShowDialog(AnnotationEditorDialogName, parameters, result =>
            {
                if (result.Result != ButtonResult.OK || !result.Parameters.TryGetValue(AnnotationEditorDialogViewModel.TextParameterName, out string? text) || string.IsNullOrWhiteSpace(text)) return;
                annotation.BeginAnnotationEdit();
                try
                {
                    annotation.UpdateAnnotationText(text);
                    annotation.CompleteAnnotationEdit();
                }
                catch
                {
                    annotation.CancelAnnotationEdit();
                    throw;
                }
                RebuildSelectedMeasurementProperties();
            });
        }

        private bool CanCreateReview() => !IsReviewBusy && SelectedMeasurement is not null && _measurementContext.ActiveInstanceKey is not null;

        private void CreateReview()
        {
            if (!CanCreateReview()) return;
            ViewportMeasurementViewModel measurement = SelectedMeasurement!;
            ImagingMeasurementInstanceKey key = _measurementContext.ActiveInstanceKey!;
            _ = PrepareReviewAsync(measurement, key);
        }

        private async Task PrepareReviewAsync(ViewportMeasurementViewModel measurement, ImagingMeasurementInstanceKey key)
        {
            if (IsReviewBusy) return;
            IsReviewBusy = true;
            ReviewErrorMessage = string.Empty;
            try
            {
                IImagingSessionChange? pending = _changeTracker.UnsavedChanges.SingleOrDefault(change => change.Identity.EntityType == "Measurement" && change.Identity.EntityId == measurement.Id);
                if (pending is not null)
                {
                    if (pending.State == ImagingSessionChangeState.Deleted) throw new InvalidOperationException("The selected measurement is pending deletion.");
                    var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var parameters = new DialogParameters { { ReviewMeasurementSaveDialogViewModel.SubjectParameterName, measurement.DisplayTitle } };
                    _dialogService.ShowDialog(ReviewMeasurementSaveDialogName, parameters, result => completion.TrySetResult(result.Result == ButtonResult.OK));
                    if (!await completion.Task.WaitAsync(_applicationStopping)) return;

                    // Only the selected measurement may be committed before opening its review.
                    ImagingSessionSaveResult saved = await _imagingSessionApplicationService.SaveMeasurementAsync(measurement.Id, _applicationStopping);
                    if (saved.SnapshotChangeCount != 1 || saved.AcknowledgedChangeCount != 1) throw new InvalidOperationException("The selected measurement changed during saving.");
                }

                // A changed selection must not redirect the review to a different measurement.
                if (SelectedMeasurement?.Id != measurement.Id || _measurementContext.ActiveInstanceKey != key) return;
                IsReviewBusy = false;
                ShowReviewCreateDialog(measurement, key);
            }
            catch (OperationCanceledException) when (_applicationStopping.IsCancellationRequested) { }
            catch (Exception) { ReviewErrorMessage = Resources.ResourceManager.GetString("ReviewMeasurementSave_Failed") ?? "The measurement could not be saved. Please try again."; }
            finally { IsReviewBusy = false; }
        }

        private void ShowReviewCreateDialog(ViewportMeasurementViewModel measurement, ImagingMeasurementInstanceKey key)
        {
            var parameters = new DialogParameters
            {
                { ReviewCreateDialogViewModel.SubjectParameterName, measurement.DisplayTitle },
                { ReviewCreateDialogViewModel.StudyParameterName, key.StudyInstanceUid },
                { ReviewCreateDialogViewModel.SeriesParameterName, key.SeriesInstanceUid },
                { ReviewCreateDialogViewModel.FrameParameterName, key.FrameIndex }
            };
            _dialogService.ShowDialog(ReviewCreateDialogName, parameters, result =>
            {
                if (result.Result != ButtonResult.OK || !result.Parameters.TryGetValue(ReviewCreateDialogViewModel.CommentParameterName, out string? comment) || string.IsNullOrWhiteSpace(comment) || !result.Parameters.TryGetValue(ReviewCreateDialogViewModel.AssignedUserIdParameterName, out int assignedUserId)) return;
                if (SelectedMeasurement?.Id != measurement.Id || _measurementContext.ActiveInstanceKey != key) return;
                _ = CreateReviewAsync(comment, assignedUserId);
            });
        }

        private async Task CreateReviewAsync(string comment, int assignedUserId)
        {
            if (SelectedMeasurement is not { } measurement || _measurementContext.ActiveInstanceKey is not { } key) return;
            IsReviewBusy = true; ReviewErrorMessage = string.Empty;
            try
            {
                var subject = new ReviewSubjectReference { SubjectType = ReviewSubjectType.Measurement, SubjectEntityId = measurement.Id, StudyInstanceUid = key.StudyInstanceUid, SeriesInstanceUid = key.SeriesInstanceUid, SopInstanceUid = key.SopInstanceUid, FrameIndex = key.FrameIndex };
                ReviewThread createdReview = await _reviewService.CreateThreadAsync(new CreateReviewThreadRequest { Subject = subject, SubjectDisplayTextSnapshot = measurement.DisplayTitle, InitialComment = comment, AssignedToUserId = assignedUserId }, _applicationStopping);
                await LoadSelectedMeasurementReviewsCoreAsync(measurement, key);
                _reviewWindowService.Show(createdReview.Id);
            }
            catch (Exception exception) { ReviewErrorMessage = exception.Message; }
            finally { IsReviewBusy = false; }
        }

        private async Task LoadSelectedMeasurementReviewsAsync()
        {
            if (IsReviewBusy) return;
            if (SelectedMeasurement is not { } measurement || _measurementContext.ActiveInstanceKey is not { } key) { SelectedMeasurementReviews = []; ReviewErrorMessage = string.Empty; return; }
            IsReviewBusy = true; ReviewErrorMessage = string.Empty;
            try { await LoadSelectedMeasurementReviewsCoreAsync(measurement, key); }
            catch (Exception exception) { SelectedMeasurementReviews = []; ReviewErrorMessage = exception.Message; }
            finally { IsReviewBusy = false; }
        }

        private async Task LoadSelectedMeasurementReviewsCoreAsync(ViewportMeasurementViewModel measurement, ImagingMeasurementInstanceKey key)
        {
            var subject = new ReviewSubjectReference { SubjectType = ReviewSubjectType.Measurement, SubjectEntityId = measurement.Id, StudyInstanceUid = key.StudyInstanceUid, SeriesInstanceUid = key.SeriesInstanceUid, SopInstanceUid = key.SopInstanceUid, FrameIndex = key.FrameIndex };
            SelectedMeasurementReviews = await _reviewService.GetThreadsForSubjectAsync(subject, _applicationStopping);
        }

        private void RaiseReviewCommandStates()
        {
            CreateReviewCommand.RaiseCanExecuteChanged(); RefreshReviewsCommand.RaiseCanExecuteChanged(); 
        }

        private void DeleteSelectedMeasurements(IList? selectedItems)
        {
            if (selectedItems == null || selectedItems.Count == 0)
            {
                return;
            }

            var measurements = new List<ViewportMeasurementViewModel>();

            foreach (var selectedItem in selectedItems)
            {
                if (selectedItem is ViewportMeasurementViewModel measurement)
                {
                    measurements.Add(measurement);
                }
            }

            if (measurements.Count == 0)
            {
                return;
            }

            _measurementContext.DeleteMeasurements(measurements);

            RaiseMeasurementPropertiesChanged();
        }

        private void DetachSelectedMeasurement()
        {
            _observedSelectedMeasurement?.PropertyChanged -= OnSelectedMeasurementPropertyChanged;
            _observedSelectedMeasurement = null;
        }

        private DicomFileMetadata? GetCurrentDicomMetadata()
        {
            if (SelectedSeries == null)
            {
                return null;
            }

            var metadata = _core.ImagingService!.ImagingStudyService!.GetDicomMetadataForSeries(SelectedSeries.Id);

            if (metadata.Count == 0)
            {
                return null;
            }

            var index = _currentSlice - 1;

            if (index < 0 || index >= metadata.Count)
            {
                return null;
            }

            return metadata[index];
        }

        private void OnActiveToolChanged(object? sender, ImagingToolChangedEventArgs e)
        {
            if (e.NewTool == ImagingTool.Measure) ShowMeasurements();
        }

        private void OnMeasurementContextPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (!string.Equals(e.PropertyName, nameof(IImagingMeasurementContext.ActiveMeasurements), StringComparison.Ordinal)
                && !string.Equals(e.PropertyName, nameof(IImagingMeasurementContext.ActiveInstanceKey), StringComparison.Ordinal)
                && !string.Equals(e.PropertyName, nameof(IImagingMeasurementContext.SelectedMeasurement), StringComparison.Ordinal)
                && !string.Equals(e.PropertyName, nameof(IImagingMeasurementContext.HasSelectedMeasurement), StringComparison.Ordinal)) return;

            if (!ReferenceEquals(_observedSelectedMeasurement, SelectedMeasurement))
            {
                if (SelectedMeasurement is not null) ShowMeasurements();
                RebuildSelectedMeasurementProperties();
            }
            IsReviewBusy = false;
            RaiseMeasurementPropertiesChanged();
            RaiseReviewCommandStates();
        }

        private void OnSelectedMeasurementPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (sender is not ViewportMeasurementViewModel measurement || !ReferenceEquals(measurement, SelectedMeasurement)) return;

            if (measurement.MeasurementType == MeasurementType.Ellipse)
            {
                if (e.PropertyName is null or "" or
                    nameof(ViewportMeasurementViewModel.EllipseData) or
                    nameof(ViewportMeasurementViewModel.EllipseMajorAxis) or
                    nameof(ViewportMeasurementViewModel.EllipseMinorAxis) or
                    nameof(ViewportMeasurementViewModel.EllipseMajorAxisText) or
                    nameof(ViewportMeasurementViewModel.EllipseMinorAxisText) or
                    nameof(ViewportMeasurementViewModel.EllipseOrientationDegrees) or
                    nameof(ViewportMeasurementViewModel.EllipseOrientationText))
                {
                    UpdateLiveEllipseProperties(measurement);
                }

                if (e.PropertyName is null or "" or
                    nameof(ViewportMeasurementViewModel.EllipsePixelCount) or
                    nameof(ViewportMeasurementViewModel.EllipseMinimum) or
                    nameof(ViewportMeasurementViewModel.EllipseMaximum) or
                    nameof(ViewportMeasurementViewModel.EllipseAverage) or
                    nameof(ViewportMeasurementViewModel.EllipseMinimumText) or
                    nameof(ViewportMeasurementViewModel.EllipseMaximumText) or
                    nameof(ViewportMeasurementViewModel.EllipseAverageText))
                {
                    UpdateEllipseStatisticsProperties(measurement);
                }

                return;
            }

            if (measurement.MeasurementType == MeasurementType.Polygon)
            {
                if (e.PropertyName is null or "" or nameof(ViewportMeasurementViewModel.PolygonData) or nameof(ViewportMeasurementViewModel.PolygonArea) or nameof(ViewportMeasurementViewModel.PolygonPerimeter)) UpdateLivePolygonProperties(measurement);
                if (e.PropertyName is null or "" or nameof(ViewportMeasurementViewModel.PolygonData) or nameof(ViewportMeasurementViewModel.PolygonPixelCount) or nameof(ViewportMeasurementViewModel.PolygonMinimum) or nameof(ViewportMeasurementViewModel.PolygonMaximum) or nameof(ViewportMeasurementViewModel.PolygonAverage)) UpdatePolygonStatisticsProperties(measurement);
                return;
            }

            if (measurement.MeasurementType == MeasurementType.Freehand)
            {
                if (e.PropertyName is null or "" or nameof(ViewportMeasurementViewModel.FreehandData) or nameof(ViewportMeasurementViewModel.FreehandArea) or nameof(ViewportMeasurementViewModel.FreehandPerimeter) or nameof(ViewportMeasurementViewModel.FreehandAreaText) or nameof(ViewportMeasurementViewModel.FreehandPerimeterText)) UpdateLiveFreehandProperties(measurement);
                if (e.PropertyName is null or "" or nameof(ViewportMeasurementViewModel.FreehandData) or nameof(ViewportMeasurementViewModel.FreehandPixelCount) or nameof(ViewportMeasurementViewModel.FreehandMinimum) or nameof(ViewportMeasurementViewModel.FreehandMaximum) or nameof(ViewportMeasurementViewModel.FreehandAverage) or nameof(ViewportMeasurementViewModel.FreehandMinimumText) or nameof(ViewportMeasurementViewModel.FreehandMaximumText) or nameof(ViewportMeasurementViewModel.FreehandAverageText)) UpdateFreehandStatisticsProperties(measurement);
                return;
            }

            if (measurement.MeasurementType != MeasurementType.Rectangle) return;

            if (e.PropertyName is null or "" or
                nameof(ViewportMeasurementViewModel.RectangleCenterImageX) or
                nameof(ViewportMeasurementViewModel.RectangleCenterImageY) or
                nameof(ViewportMeasurementViewModel.RectangleImagePositionXText) or
                nameof(ViewportMeasurementViewModel.RectangleImagePositionYText) or
                nameof(ViewportMeasurementViewModel.RectangleWidth) or
                nameof(ViewportMeasurementViewModel.RectangleHeight) or
                nameof(ViewportMeasurementViewModel.RectangleWidthText) or
                nameof(ViewportMeasurementViewModel.RectangleHeightText) or
                nameof(ViewportMeasurementViewModel.RectangleOrientationDegrees) or
                nameof(ViewportMeasurementViewModel.RectangleOrientationText))
            {
                UpdateLiveRectangleProperties(measurement);
            }

            if (e.PropertyName is null or "" or
                nameof(ViewportMeasurementViewModel.RectanglePixelCount) or
                nameof(ViewportMeasurementViewModel.RectangleMinimum) or
                nameof(ViewportMeasurementViewModel.RectangleMaximum) or
                nameof(ViewportMeasurementViewModel.RectangleAverage) or
                nameof(ViewportMeasurementViewModel.RectangleMinimumText) or
                nameof(ViewportMeasurementViewModel.RectangleMaximumText) or
                nameof(ViewportMeasurementViewModel.RectangleAverageText))
            {
                UpdateRectangleStatisticsProperties(measurement);
            }
        }

        private void OnSelectedSeriesChanged(object? sender, SeriesSelectionChangedEventArgs e) => ApplySelection(e.SelectedStudy, e.SelectedSeries);

        private void OnViewportStateChanged(object? sender, ImagingViewportStateChangedEventArgs e)
        {
            if (_currentSlice == e.State.CurrentSlice)
            {
                return;
            }

            _currentSlice = e.State.CurrentSlice;

            RebuildProperties();
        }

        private void RaiseMeasurementPropertiesChanged()
        {
            RaisePropertyChanged(nameof(ActiveMeasurements));
            RaisePropertyChanged(nameof(SelectedMeasurement));
            RaisePropertyChanged(nameof(HasSelectedMeasurement));
            RaisePropertyChanged(nameof(HasSelectedAngleMeasurement));
            RaisePropertyChanged(nameof(HasSelectedAnnotationMeasurement));
            RaisePropertyChanged(nameof(HasSelectedNonAnnotationMeasurement));
            EditAnnotationCommand.RaiseCanExecuteChanged();
        }

        private void RebuildProperties()
        {
            Properties.Clear();

            if (SelectedSeries == null)
            {
                AddProperty(GetLocalizedResource("PropertiesPanel_Status"), GetLocalizedResource("PropertiesPanel_Series_None"));
                return;
            }

            AddSection(GetLocalizedResource("PropertiesPanel_Series"));

            AddProperty(GetLocalizedResource("PropertiesPanel_Name"), SelectedSeries.Name);
            AddProperty(GetLocalizedResource("PropertiesPanel_Modality"), SelectedSeries.Modality);
            AddProperty(GetLocalizedResource("PropertiesPanel_Description"), SelectedSeries.Description);
            AddProperty(GetLocalizedResource("PropertiesPanel_Images"), SelectedSeries.ImageCount.ToString());

            if (SelectedSeries.SeriesNumber.HasValue)
            {
                AddProperty(GetLocalizedResource("PropertiesPanel_SeriesNumber"), SelectedSeries.SeriesNumber.Value.ToString());
            }

            AddProperty(GetLocalizedResource("PropertiesPanel_SeriesId"), SelectedSeries.Id);

            if (!string.IsNullOrWhiteSpace(SelectedSeries.StudyId))
            {
                AddProperty(GetLocalizedResource("PropertiesPanel_StudyId"), SelectedSeries.StudyId);
            }

            var files = _core.ImagingService!.ImagingStudyService!.GetFilesForSeries(SelectedSeries.Id);

            AddProperty(GetLocalizedResource("PropertiesPanel_Files"), files.Count.ToString());

            var currentMetadata = GetCurrentDicomMetadata();

            if (currentMetadata != null)
            {
                AddDicomMetadata(currentMetadata);
            }
        }

        private void RebuildSelectedMeasurementProperties()
        {
            ResetSelectedMeasurementPropertyReferences();
            SelectedMeasurementProperties.Clear();
            AttachSelectedMeasurement();
            AddPatientCoordinateProperties();
            if (SelectedMeasurement is { MeasurementType: MeasurementType.Ellipse } ellipse)
            {
                _ellipseMajorAxisProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_EllipseMajorAxis"), ellipse.EllipseMajorAxisText);
                _ellipseMinorAxisProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_EllipseMinorAxis"), ellipse.EllipseMinorAxisText);
                _ellipseOrientationProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_EllipseOrientation"), ellipse.EllipseOrientationText);
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_FrameIndex"), ellipse.FrameIndex?.ToString(_cultureService.CurrentCulture) ?? "-");
                _ellipsePixelCountProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_EllipsePixelCount"), ellipse.EllipsePixelCount.ToString(_cultureService.CurrentCulture));
                _ellipseMinimumProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_EllipseMinimum"), ellipse.EllipseMinimumText);
                _ellipseMaximumProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_EllipseMaximum"), ellipse.EllipseMaximumText);
                _ellipseAverageProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_EllipseAverage"), ellipse.EllipseAverageText);
                AddDiameterProperties(SelectedMeasurement);
                return;
            }

            if (SelectedMeasurement is { MeasurementType: MeasurementType.Polygon } polygon)
            {
                _polygonAreaProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonArea"), polygon.PolygonAreaText);
                _polygonPerimeterProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonPerimeter"), polygon.PolygonPerimeterText);
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_FrameIndex"), polygon.FrameIndex?.ToString(_cultureService.CurrentCulture) ?? "-");
                _polygonPixelCountProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonPixelCount"), polygon.PolygonPixelCount.ToString(_cultureService.CurrentCulture));
                _polygonMinimumProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonMinimum"), polygon.PolygonMinimumText);
                _polygonMaximumProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonMaximum"), polygon.PolygonMaximumText);
                _polygonAverageProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonAverage"), polygon.PolygonAverageText);
                AddDiameterProperties(SelectedMeasurement);
                return;
            }

            if (SelectedMeasurement is { MeasurementType: MeasurementType.Annotation } annotation)
            {
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_AnnotationPositionX"), annotation.AnnotationImageX.ToString("0.##", _cultureService.CurrentCulture));
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_AnnotationPositionY"), annotation.AnnotationImageY.ToString("0.##", _cultureService.CurrentCulture));
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_FrameIndex"), annotation.FrameIndex?.ToString(_cultureService.CurrentCulture) ?? "-");
                return;
            }

            if (SelectedMeasurement is { MeasurementType: MeasurementType.Freehand } freehand)
            {
                _freehandAreaProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonArea"), freehand.FreehandAreaText);
                _freehandPerimeterProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonPerimeter"), freehand.FreehandPerimeterText);
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_FrameIndex"), freehand.FrameIndex?.ToString(_cultureService.CurrentCulture) ?? "-");
                _freehandPixelCountProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonPixelCount"), freehand.FreehandPixelCount.ToString(_cultureService.CurrentCulture));
                _freehandMinimumProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonMinimum"), freehand.FreehandMinimumText);
                _freehandMaximumProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonMaximum"), freehand.FreehandMaximumText);
                _freehandAverageProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PolygonAverage"), freehand.FreehandAverageText);
                AddDiameterProperties(SelectedMeasurement);
                return;
            }

            if (SelectedMeasurement is not { MeasurementType: MeasurementType.Rectangle } rectangle) return;
            _rectangleWidthProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_RectangleWidth"), rectangle.RectangleWidthText);
            _rectangleHeightProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_RectangleHeight"), rectangle.RectangleHeightText);
            _rectangleOrientationProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_RectangleOrientation"), rectangle.RectangleOrientationText);
            _rectangleImagePositionXProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_RectangleImagePositionX"), rectangle.RectangleImagePositionXText);
            _rectangleImagePositionYProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_RectangleImagePositionY"), rectangle.RectangleImagePositionYText);
            AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_FrameIndex"), rectangle.FrameIndex?.ToString(_cultureService.CurrentCulture) ?? "-");
            _rectanglePixelCountProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_RectanglePixelCount"), rectangle.RectanglePixelCount.ToString(_cultureService.CurrentCulture));
            _rectangleMinimumProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_RectangleMinimum"), rectangle.RectangleMinimumText);
            _rectangleMaximumProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_RectangleMaximum"), rectangle.RectangleMaximumText);
            _rectangleAverageProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_RectangleAverage"), rectangle.RectangleAverageText);
            AddDiameterProperties(rectangle);
        }

        private void ResetSelectedMeasurementPropertyReferences()
        {
            _ellipseMajorAxisProperty = null;
            _ellipseMinorAxisProperty = null;
            _ellipseOrientationProperty = null;
            _ellipsePixelCountProperty = null;
            _ellipseMinimumProperty = null;
            _ellipseMaximumProperty = null;
            _ellipseAverageProperty = null;
            _freehandAreaProperty = null;
            _freehandPerimeterProperty = null;
            _freehandPixelCountProperty = null;
            _freehandMinimumProperty = null;
            _freehandMaximumProperty = null;
            _freehandAverageProperty = null;
            _minimumDiameterProperty = null;
            _maximumDiameterProperty = null;
            _meanDiameterProperty = null;
            _equivalentCircularDiameterProperty = null;
            _polygonAreaProperty = null;
            _polygonPerimeterProperty = null;
            _polygonPixelCountProperty = null;
            _polygonMinimumProperty = null;
            _polygonMaximumProperty = null;
            _polygonAverageProperty = null;
            _rectangleWidthProperty = null;
            _rectangleHeightProperty = null;
            _rectangleOrientationProperty = null;
            _rectangleImagePositionXProperty = null;
            _rectangleImagePositionYProperty = null;
            _rectanglePixelCountProperty = null;
            _rectangleMinimumProperty = null;
            _rectangleMaximumProperty = null;
            _rectangleAverageProperty = null;
        }

        private void UpdateEllipseStatisticsProperties(ViewportMeasurementViewModel ellipse)
        {
            _ellipsePixelCountProperty?.Value = ellipse.EllipsePixelCount.ToString(_cultureService.CurrentCulture);
            _ellipseMinimumProperty?.Value = ellipse.EllipseMinimumText;
            _ellipseMaximumProperty?.Value = ellipse.EllipseMaximumText;
            _ellipseAverageProperty?.Value = ellipse.EllipseAverageText;
        }

        private void AddPatientCoordinateProperties()
        {
            if (SelectedMeasurement is null) return;

            AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PatientPositionReference"), GetLocalizedResource(SelectedMeasurement.PatientCoordinateReferenceResourceKey), PropertyItemLayout.Detail);
            bool isAvailable = SelectedMeasurement.TryGetPatientCoordinate(_patientCoordinateService, out var coordinate, out bool usesBipedPatientAxes);
            if (!isAvailable)
            {
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PatientPosition"), GetLocalizedResource("Measurement_PatientCoordinateUnavailable"));
                return;
            }

            if (usesBipedPatientAxes)
            {
                AddAnatomicalCoordinateProperty(coordinate.X, "Measurement_PatientLeft", "Measurement_PatientRight", "Measurement_PatientLeftRight");
                AddAnatomicalCoordinateProperty(coordinate.Y, "Measurement_PatientPosterior", "Measurement_PatientAnterior", "Measurement_PatientAnteriorPosterior");
                AddAnatomicalCoordinateProperty(coordinate.Z, "Measurement_PatientSuperior", "Measurement_PatientInferior", "Measurement_PatientSuperiorInferior");
            }
            else
            {
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PatientX"), FormatPatientCoordinate(coordinate.X, 2));
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PatientY"), FormatPatientCoordinate(coordinate.Y, 2));
                AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PatientZ"), FormatPatientCoordinate(coordinate.Z, 2));
            }

            AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_PatientTechnicalLps"), string.Format(_cultureService.CurrentCulture, GetLocalizedResource("Measurement_PatientTechnicalLpsFormat"), coordinate.X, coordinate.Y, coordinate.Z), PropertyItemLayout.Technical);
        }

        private void AddAnatomicalCoordinateProperty(double value, string positiveResourceKey, string negativeResourceKey, string zeroResourceKey)
        {
            const double ZeroToleranceMillimeters = 0.005;
            bool isOrigin = Math.Abs(value) < ZeroToleranceMillimeters;
            string label = GetLocalizedResource(isOrigin ? zeroResourceKey : value > 0 ? positiveResourceKey : negativeResourceKey);
            AddSelectedMeasurementProperty(label, isOrigin ? GetLocalizedResource("Measurement_PatientAxisOrigin") : FormatPatientCoordinate(Math.Abs(value), 2));
        }

        private string FormatPatientCoordinate(double value, int decimals) => string.Format(_cultureService.CurrentCulture, decimals == 2 ? GetLocalizedResource("Measurement_PatientCoordinateClinicalFormat") : GetLocalizedResource("Measurement_PatientCoordinateFormat"), value);

        private void AddDiameterProperties(ViewportMeasurementViewModel measurement)
        {
            _minimumDiameterProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_MinimumDiameter"), measurement.MinimumDiameterText);
            _maximumDiameterProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_MaximumDiameter"), measurement.MaximumDiameterText);
            _meanDiameterProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_MeanDiameter"), measurement.MeanDiameterText);
            _equivalentCircularDiameterProperty = AddSelectedMeasurementProperty(GetLocalizedResource("Measurement_EquivalentCircularDiameter"), measurement.EquivalentCircularDiameterText);
        }

        private void UpdateDiameterProperties(ViewportMeasurementViewModel measurement)
        {
            _minimumDiameterProperty?.Value = measurement.MinimumDiameterText;
            _maximumDiameterProperty?.Value = measurement.MaximumDiameterText;
            _meanDiameterProperty?.Value = measurement.MeanDiameterText;
            _equivalentCircularDiameterProperty?.Value = measurement.EquivalentCircularDiameterText;
        }

        private void UpdateLiveEllipseProperties(ViewportMeasurementViewModel ellipse)
        {
            _ellipseMajorAxisProperty?.Value = ellipse.EllipseMajorAxisText;
            _ellipseMinorAxisProperty?.Value = ellipse.EllipseMinorAxisText;
            _ellipseOrientationProperty?.Value = ellipse.EllipseOrientationText;
            UpdateDiameterProperties(ellipse);
        }

        private void UpdateLiveFreehandProperties(ViewportMeasurementViewModel freehand)
        {
            _freehandAreaProperty?.Value = freehand.FreehandAreaText;
            _freehandPerimeterProperty?.Value = freehand.FreehandPerimeterText;
            UpdateDiameterProperties(freehand);
        }

        private void UpdateFreehandStatisticsProperties(ViewportMeasurementViewModel freehand)
        {
            _freehandPixelCountProperty?.Value = freehand.FreehandPixelCount.ToString(_cultureService.CurrentCulture);
            _freehandMinimumProperty?.Value = freehand.FreehandMinimumText;
            _freehandMaximumProperty?.Value = freehand.FreehandMaximumText;
            _freehandAverageProperty?.Value = freehand.FreehandAverageText;
        }

        private void UpdateLivePolygonProperties(ViewportMeasurementViewModel polygon)
        {
            _polygonAreaProperty?.Value = polygon.PolygonAreaText;
            _polygonPerimeterProperty?.Value = polygon.PolygonPerimeterText;
            UpdateDiameterProperties(polygon);
        }

        private void UpdatePolygonStatisticsProperties(ViewportMeasurementViewModel polygon)
        {
            _polygonPixelCountProperty?.Value = polygon.PolygonPixelCount.ToString(_cultureService.CurrentCulture);
            _polygonMinimumProperty?.Value = polygon.PolygonMinimumText;
            _polygonMaximumProperty?.Value = polygon.PolygonMaximumText;
            _polygonAverageProperty?.Value = polygon.PolygonAverageText;
        }

        private void UpdateLiveRectangleProperties(ViewportMeasurementViewModel rectangle)
        {
            _rectangleWidthProperty?.Value = rectangle.RectangleWidthText;
            _rectangleHeightProperty?.Value = rectangle.RectangleHeightText;
            _rectangleOrientationProperty?.Value = rectangle.RectangleOrientationText;
            _rectangleImagePositionXProperty?.Value = rectangle.RectangleImagePositionXText;
            _rectangleImagePositionYProperty?.Value = rectangle.RectangleImagePositionYText;
            UpdateDiameterProperties(rectangle);
        }

        private void UpdateRectangleStatisticsProperties(ViewportMeasurementViewModel rectangle)
        {
            _rectanglePixelCountProperty?.Value = rectangle.RectanglePixelCount.ToString(_cultureService.CurrentCulture);
            _rectangleMinimumProperty?.Value = rectangle.RectangleMinimumText;
            _rectangleMaximumProperty?.Value = rectangle.RectangleMaximumText;
            _rectangleAverageProperty?.Value = rectangle.RectangleAverageText;
        }
    }
}