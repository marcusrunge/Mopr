using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Bases;
using Microsoft.Extensions.Logging;

namespace MarcusRunge.Mopr.Workbench.Services.Dicom.Implementations
{
    internal sealed class Dicom : DicomBase
    {
        internal Dicom(ILogger? logger) : base(logger)
        {
            _metadataService = DicomMetadataService.Create(this, CreationLifetime.Scoped);
            _importService = DicomImportService.Create(this, CreationLifetime.Scoped);
            _imageService = DicomImageService.Create(this, CreationLifetime.Scoped);
            _patientCoordinateService = Implementations.PatientCoordinateService.Create(this, CreationLifetime.Scoped);
        }
    }
}