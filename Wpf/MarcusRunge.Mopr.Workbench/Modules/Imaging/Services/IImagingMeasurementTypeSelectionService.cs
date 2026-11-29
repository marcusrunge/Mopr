using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using System;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Services
{
    /// <summary>
    /// Provides the shared active measurement type for the imaging tool.
    /// </summary>
    public interface IImagingMeasurementTypeSelectionService
    {
        event EventHandler? ActiveMeasurementTypeChanged;

        MeasurementType ActiveMeasurementType { get; }

        void SetActiveMeasurementType(MeasurementType measurementType);
    }
}
