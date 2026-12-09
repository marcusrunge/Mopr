using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;

namespace MarcusRunge.Mopr.Workbench.Services.Dicom.Contracts
{
    public interface IPatientCoordinateService
    {
        bool TryMap(DicomImageFrame frame, double pixelX, double pixelY, out PatientCoordinate coordinate);
        bool TryMap(DicomPatientGeometry geometry, double pixelX, double pixelY, out PatientCoordinate coordinate);
    }
}
