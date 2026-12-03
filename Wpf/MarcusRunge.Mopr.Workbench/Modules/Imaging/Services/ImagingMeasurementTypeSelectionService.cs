using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using System;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Services
{
    /// <summary>
    /// Stores the selected measurement type shared by the imaging command bar and viewports.
    /// </summary>
    public sealed class ImagingMeasurementTypeSelectionService : IImagingMeasurementTypeSelectionService
    {
        private MeasurementType _activeMeasurementType = MeasurementType.Length;

        public event EventHandler? ActiveMeasurementTypeChanged;

        public MeasurementType ActiveMeasurementType => _activeMeasurementType;

        public void SetActiveMeasurementType(MeasurementType measurementType)
        {
            if (measurementType is not (MeasurementType.Length or MeasurementType.Angle or MeasurementType.Ellipse or MeasurementType.Rectangle or MeasurementType.Polygon or MeasurementType.Freehand or MeasurementType.Annotation)) throw new ArgumentOutOfRangeException(nameof(measurementType), measurementType, "The measurement type is not available in the imaging tool.");
            if (_activeMeasurementType == measurementType) return;

            _activeMeasurementType = measurementType;
            ActiveMeasurementTypeChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}