using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;
using System.Threading;
using System.Threading.Tasks;

namespace MarcusRunge.Mopr.Workbench.Services.Dicom.Implementations
{
    internal sealed class PatientCoordinateService : CreateableBindableBase<IPatientCoordinateService, PatientCoordinateService, IDicomBase>, IPatientCoordinateService
    {
        public bool TryMap(DicomImageFrame frame, double pixelX, double pixelY, out PatientCoordinate coordinate)
        {
            coordinate = default;
            return frame?.PatientGeometry is not null && TryMap(frame.PatientGeometry, pixelX, pixelY, out coordinate);
        }

        public bool TryMap(DicomPatientGeometry geometry, double pixelX, double pixelY, out PatientCoordinate coordinate)
        {
            coordinate = default;
            if (geometry is null || !IsFinite(pixelX) || !IsFinite(pixelY)) return false;

            coordinate = new PatientCoordinate(geometry.ImagePosition.X + geometry.ColumnDirection.X * geometry.PixelSpacingX * pixelX + geometry.RowDirection.X * geometry.PixelSpacingY * pixelY, geometry.ImagePosition.Y + geometry.ColumnDirection.Y * geometry.PixelSpacingX * pixelX + geometry.RowDirection.Y * geometry.PixelSpacingY * pixelY, geometry.ImagePosition.Z + geometry.ColumnDirection.Z * geometry.PixelSpacingX * pixelX + geometry.RowDirection.Z * geometry.PixelSpacingY * pixelY);
            return true;
        }

        protected override void OnCreate(IDicomBase @base)
        { }

        protected override Task OnCreateAsync(IDicomBase @base, CancellationToken cancellationToken)        { OnCreate(@base); return Task.CompletedTask; }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}