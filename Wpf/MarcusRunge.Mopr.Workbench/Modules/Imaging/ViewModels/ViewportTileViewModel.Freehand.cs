using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Services;
using System;
using System.Collections.ObjectModel;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed partial class ViewportTileViewModel
    {
        public bool BeginFreehandMeasurement(double imageX, double imageY)
        {
            if (_activeMeasurementType != MeasurementType.Freehand || CurrentDicomFrame is null || _measurementInstanceKey is null || !double.IsFinite(imageX) || !double.IsFinite(imageY)) return false;
            ResetMeasurementDraft();
            _measurementState.SetMeasurementType(MeasurementType.Freehand);
            _measurementState.TrySetNextPoint(imageX, imageY);
            ActiveMeasurementDraft = ViewportMeasurementViewModel.CreateNewFreehandDraft(new Point2D { X = imageX, Y = imageY });
            ActiveMeasurementDraft.SetDicomFrameContext(CurrentDicomFrame);
            RaiseMeasurementPropertiesChanged();
            return true;
        }

        public bool AppendFreehandMeasurementPoint(double imageX, double imageY)
        {
            if (ActiveMeasurementDraft?.MeasurementType != MeasurementType.Freehand || !_measurementState.TrySetNextPoint(imageX, imageY)) return false;
            bool added = ActiveMeasurementDraft.AddFreehandDraftPoint(imageX, imageY);
            if (added) RaiseMeasurementPropertiesChanged();
            return added;
        }

        public bool CompleteFreehandMeasurement()
        {
            if (_activeMeasurementType != MeasurementType.Freehand || ActiveMeasurementDraft is not { } draft || !draft.CompleteFreehand())
            {
                ResetMeasurementDraft();
                RaiseMeasurementPropertiesChanged();
                return false;
            }
            draft.SetDicomFrameContext(CurrentDicomFrame);
            ImagingMeasurementInstanceKey instanceKey = _measurementInstanceKey ?? throw new InvalidOperationException("The displayed DICOM instance is not resolved for freehand measurement creation.");
            _measurementSessionStore.Create(instanceKey, draft);
            ObservableCollection<ViewportMeasurementViewModel> registeredMeasurements = _measurementSessionStore.GetMeasurements(instanceKey);
            if (!ReferenceEquals(Measurements, registeredMeasurements)) Measurements = registeredMeasurements;
            _measurementState.Clear();
            ActiveMeasurementDraft = null;
            SelectedMeasurement = draft;
            RaiseMeasurementPropertiesChanged();
            return true;
        }
    }
}
