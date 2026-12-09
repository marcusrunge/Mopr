namespace MarcusRunge.Mopr.Workbench.Services.Dicom.Models
{
    /// <summary>
    /// Represents one position in the DICOM patient coordinate system, expressed in millimeters.
    /// </summary>
    public readonly struct PatientCoordinate
    {
        public PatientCoordinate(double x, double y, double z) { X = x; Y = y; Z = z; }
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
    }
}
