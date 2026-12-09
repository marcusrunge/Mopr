namespace MarcusRunge.Mopr.Workbench.Services.Dicom.Models
{
    /// <summary>
    /// Represents a direction cosine vector in the DICOM patient coordinate system.
    /// </summary>
    public readonly struct PatientDirection
    {
        public PatientDirection(double x, double y, double z) { X = x; Y = y; Z = z; }
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        internal double LengthSquared => X * X + Y * Y + Z * Z;
        internal double Dot(PatientDirection other) => X * other.X + Y * other.Y + Z * other.Z;
    }
}
