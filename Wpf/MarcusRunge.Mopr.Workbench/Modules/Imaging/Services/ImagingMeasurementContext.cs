using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Services
{
    public sealed class ImagingMeasurementContext : BindableBase, IImagingMeasurementContext
    {
        private readonly ObservableCollection<ViewportMeasurementViewModel> _emptyMeasurements = [];

        private ViewportTileViewModel? _activeViewport;
        private ObservableCollection<ViewportMeasurementViewModel>? _observedMeasurements;

        public ObservableCollection<ViewportMeasurementViewModel> ActiveMeasurements => _activeViewport?.Measurements ?? _emptyMeasurements;
        public ImagingMeasurementInstanceKey? ActiveInstanceKey => _activeViewport?.ActiveMeasurementInstanceKey;

        public bool HasSelectedMeasurement => SelectedMeasurement != null;

        public ViewportMeasurementViewModel? SelectedMeasurement
        {
            get => _activeViewport?.SelectedMeasurement;
            set
            {
                if (_activeViewport == null)
                {
                    return;
                }

                _activeViewport.SelectMeasurement(value);

                RaiseMeasurementContextChanged();
            }
        }

        public void DeleteMeasurements(IEnumerable<ViewportMeasurementViewModel> measurements)
        {
            if (_activeViewport == null)
            {
                return;
            }

            _activeViewport.DeleteMeasurements(measurements);

            RaiseMeasurementContextChanged();
        }

        public bool TryNavigateToMeasurement(string seriesInstanceUid, string sopInstanceUid, int frameIndex, Guid measurementEntityId)
        {
            if (_activeViewport?.ActiveMeasurementInstanceKey is not { } key || !string.Equals(key.SeriesInstanceUid, seriesInstanceUid, StringComparison.Ordinal) || !string.Equals(key.SopInstanceUid, sopInstanceUid, StringComparison.Ordinal)) return false;
            _activeViewport.SetSlice(frameIndex + 1);
            ViewportMeasurementViewModel? measurement = _activeViewport.Measurements.FirstOrDefault(value => value.Id == measurementEntityId);
            if (measurement is null) return false;
            _activeViewport.SelectMeasurement(measurement);
            RaiseMeasurementContextChanged();
            return true;
        }

        public void SetActiveViewport(ViewportTileViewModel? viewport)
        {
            if (ReferenceEquals(_activeViewport, viewport))
            {
                return;
            }

            DetachActiveViewport();

            _activeViewport = viewport;

            AttachActiveViewport();

            RaiseMeasurementContextChanged();
        }

        private void AttachActiveViewport()
        {
            if (_activeViewport == null)
            {
                return;
            }

            _activeViewport.PropertyChanged -= OnActiveViewportPropertyChanged;
            _activeViewport.PropertyChanged += OnActiveViewportPropertyChanged;

            AttachMeasurements(_activeViewport.Measurements);
        }

        private void DetachActiveViewport()
        {
            if (_activeViewport == null)
            {
                return;
            }

            _activeViewport.PropertyChanged -= OnActiveViewportPropertyChanged;
            DetachMeasurements();
        }

        private void AttachMeasurements(ObservableCollection<ViewportMeasurementViewModel> measurements)
        {
            if (ReferenceEquals(_observedMeasurements, measurements)) return;
            DetachMeasurements();
            _observedMeasurements = measurements;
            _observedMeasurements.CollectionChanged += OnMeasurementsCollectionChanged;
            foreach (ViewportMeasurementViewModel measurement in _observedMeasurements) { measurement.PropertyChanged -= OnMeasurementPropertyChanged; measurement.PropertyChanged += OnMeasurementPropertyChanged; }
        }

        private void DetachMeasurements()
        {
            if (_observedMeasurements is null) return;
            _observedMeasurements.CollectionChanged -= OnMeasurementsCollectionChanged;
            foreach (ViewportMeasurementViewModel measurement in _observedMeasurements) measurement.PropertyChanged -= OnMeasurementPropertyChanged;
            _observedMeasurements = null;
        }

        private void OnActiveViewportPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ViewportTileViewModel.Measurements) && _activeViewport is not null) AttachMeasurements(_activeViewport.Measurements);
            if (e.PropertyName == nameof(ViewportTileViewModel.SelectedMeasurement) || e.PropertyName == nameof(ViewportTileViewModel.Measurements) || e.PropertyName == nameof(ViewportTileViewModel.ActiveMeasurementDraft) || e.PropertyName == nameof(ViewportTileViewModel.MeasurementDisplayText)) RaiseMeasurementContextChanged();
        }

        private void OnMeasurementPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is null or "" or nameof(ViewportMeasurementViewModel.DisplayTitle) or nameof(ViewportMeasurementViewModel.LabelText) or nameof(ViewportMeasurementViewModel.IsSelected) or nameof(ViewportMeasurementViewModel.Title) or nameof(ViewportMeasurementViewModel.Description) or nameof(ViewportMeasurementViewModel.RectangleData) or nameof(ViewportMeasurementViewModel.RectanglePixelCount) or nameof(ViewportMeasurementViewModel.RectangleMinimum) or nameof(ViewportMeasurementViewModel.RectangleMaximum) or nameof(ViewportMeasurementViewModel.RectangleAverage) or nameof(ViewportMeasurementViewModel.RectangleWidthText) or nameof(ViewportMeasurementViewModel.RectangleHeightText) or nameof(ViewportMeasurementViewModel.RectangleMinimumText) or nameof(ViewportMeasurementViewModel.RectangleMaximumText) or nameof(ViewportMeasurementViewModel.RectangleAverageText) or nameof(ViewportMeasurementViewModel.RectangleDimensionsText) or nameof(ViewportMeasurementViewModel.RectangleOrientationText) or nameof(ViewportMeasurementViewModel.RectangleStatisticsDetailsText) or nameof(ViewportMeasurementViewModel.RectangleImagePositionXText) or nameof(ViewportMeasurementViewModel.RectangleImagePositionYText) or nameof(ViewportMeasurementViewModel.FrameIndex))
            {
                RaiseMeasurementContextChanged();
            }
        }

        private void OnMeasurementsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (ViewportMeasurementViewModel measurement in e.OldItems)
                {
                    measurement.PropertyChanged -= OnMeasurementPropertyChanged;
                }
            }

            if (e.NewItems != null)
            {
                foreach (ViewportMeasurementViewModel measurement in e.NewItems)
                {
                    measurement.PropertyChanged -= OnMeasurementPropertyChanged;
                    measurement.PropertyChanged += OnMeasurementPropertyChanged;
                }
            }

            RaiseMeasurementContextChanged();
        }

        private void RaiseMeasurementContextChanged()
        {
            RaisePropertyChanged(nameof(ActiveMeasurements));
            RaisePropertyChanged(nameof(ActiveInstanceKey));
            RaisePropertyChanged(nameof(SelectedMeasurement));
            RaisePropertyChanged(nameof(HasSelectedMeasurement));
        }
    }
}