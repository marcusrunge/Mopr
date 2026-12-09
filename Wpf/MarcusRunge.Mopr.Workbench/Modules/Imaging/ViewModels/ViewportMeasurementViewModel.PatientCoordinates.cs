using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Dicom.Models;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed partial class ViewportMeasurementViewModel
    {
        private DicomImageFrame? _patientCoordinateFrame;

        /// <summary>
        /// Tries to resolve the measurement's canonical reference point in DICOM patient space without changing measurement state.
        /// </summary>
        public bool TryGetPatientCoordinate(IPatientCoordinateService service, out PatientCoordinate coordinate) => TryGetPatientCoordinate(service, out coordinate, out _);

        public bool TryGetPatientCoordinate(IPatientCoordinateService service, out PatientCoordinate coordinate, out bool usesBipedPatientAxes)
        {
            ArgumentNullException.ThrowIfNull(service);
            coordinate = default;
            usesBipedPatientAxes = _patientCoordinateFrame?.PatientGeometry?.UsesBipedPatientAxes == true;
            return _patientCoordinateFrame is not null && TryGetPatientReferencePoint(out var point) && service.TryMap(_patientCoordinateFrame, point.X, point.Y, out coordinate);
        }

        public string PatientCoordinateReferenceResourceKey => MeasurementType switch
        {
            MeasurementType.Length => "Measurement_PatientReferenceMidpoint",
            MeasurementType.Angle => "Measurement_PatientReferenceVertex",
            MeasurementType.Rectangle or MeasurementType.Ellipse => "Measurement_PatientReferenceRoiCenter",
            MeasurementType.Polygon or MeasurementType.Freehand => "Measurement_PatientReferenceRoiCentroid",
            MeasurementType.Annotation => "Measurement_PatientReferenceAnchor",
            _ => "Measurement_PatientReferenceUnknown"
        };

        private bool TryGetPatientReferencePoint(out Point2D point)
        {
            point = new Point2D();
            if (!IsComplete) return false;

            switch (MeasurementType)
            {
                case MeasurementType.Length when Point2ImageX.HasValue && Point2ImageY.HasValue:
                    point = CreateCenter(Point1ImageX, Point1ImageY, Point2ImageX.Value, Point2ImageY.Value);
                    return true;
                case MeasurementType.Angle when VertexImageX.HasValue && VertexImageY.HasValue:
                    point = new Point2D { X = VertexImageX.Value, Y = VertexImageY.Value };
                    return true;
                case MeasurementType.Rectangle when _rectangleData is not null:
                    point = new Point2D { X = _rectangleData.Center.X, Y = _rectangleData.Center.Y };
                    return true;
                case MeasurementType.Ellipse when _ellipseData is not null:
                    point = new Point2D { X = _ellipseData.Center.X, Y = _ellipseData.Center.Y };
                    return true;
                case MeasurementType.Polygon when _polygonData?.Points.Count > 0:
                    point = CreateAveragePoint(_polygonData.Points);
                    return true;
                case MeasurementType.Freehand when _freehandData?.Points.Count > 0:
                    point = CreateAveragePoint(_freehandData.Points);
                    return true;
                case MeasurementType.Annotation when _annotationData is not null:
                    point = new Point2D { X = _annotationData.Location.X, Y = _annotationData.Location.Y };
                    return true;
                default:
                    return false;
            }
        }

        private static Point2D CreateAveragePoint(IEnumerable<Point2D> points)
        {
            Point2D[] values = [.. points];
            double signedDoubleArea = 0, weightedX = 0, weightedY = 0;
            for (int index = 0; index < values.Length; index++)
            {
                Point2D current = values[index];
                Point2D next = values[(index + 1) % values.Length];
                double crossProduct = current.X * next.Y - next.X * current.Y;
                signedDoubleArea += crossProduct;
                weightedX += (current.X + next.X) * crossProduct;
                weightedY += (current.Y + next.Y) * crossProduct;
            }

            // Valid polygon and freehand measurements have non-zero area; the fallback protects imported legacy data without inventing patient geometry.
            return Math.Abs(signedDoubleArea) > 1e-12
                ? new Point2D { X = weightedX / (3 * signedDoubleArea), Y = weightedY / (3 * signedDoubleArea) }
                : new Point2D { X = values.Average(value => value.X), Y = values.Average(value => value.Y) };
        }

        private static Point2D CreateCenter(double firstX, double firstY, double secondX, double secondY) => new() { X = (firstX + secondX) / 2.0, Y = (firstY + secondY) / 2.0 };
    }
}
