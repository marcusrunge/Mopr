using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using System;
using System.Linq;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed partial class ViewportMeasurementViewModel
    {
        private AnnotationMeasurementData? _annotationEditSnapshot;
        /// <summary>Gets the annotation anchor X coordinate in image space.</summary>
        public double AnnotationImageX => _annotationData?.Location.X ?? 0;

        /// <summary>Gets the annotation anchor Y coordinate in image space.</summary>
        public double AnnotationImageY => _annotationData?.Location.Y ?? 0;

        /// <summary>Gets the validated annotation content.</summary>
        public string AnnotationText => _annotationData?.Text ?? string.Empty;

        public bool IsAnnotationEditing { get; private set; }

        internal AnnotationMeasurementData? AnnotationData => _annotationData?.CreateValidatedCopy();

        internal void BeginAnnotationEdit()
        {
            if (_annotationData is null || IsAnnotationEditing) throw new InvalidOperationException("Only complete annotations can enter an edit session.");
            _annotationEditSnapshot = _annotationData.CreateValidatedCopy();
            IsAnnotationEditing = true;
        }

        internal void CancelAnnotationEdit()
        {
            if (!IsAnnotationEditing || _annotationEditSnapshot is null) return;
            _annotationData = _annotationEditSnapshot;
            EndAnnotationEdit();
            RaiseAnnotationPropertiesChanged();
        }

        internal bool CompleteAnnotationEdit()
        {
            if (!IsAnnotationEditing || _annotationEditSnapshot is null || _annotationData is null) return false;
            bool changed = !_annotationData.Location.X.Equals(_annotationEditSnapshot.Location.X) || !_annotationData.Location.Y.Equals(_annotationEditSnapshot.Location.Y) || !string.Equals(_annotationData.Text, _annotationEditSnapshot.Text, StringComparison.Ordinal);
            EndAnnotationEdit();
            if (changed) RaisePropertyChanged(nameof(AnnotationData));
            return changed;
        }

        internal void UpdateAnnotationText(string text)
        {
            if (_annotationData is null) throw new InvalidOperationException("Only complete annotations can be edited.");
            _annotationData = new AnnotationMeasurementData { Version = _annotationData.Version, Location = _annotationData.Location, Text = text }.CreateValidatedCopy();
            Touch();
            RaisePropertyChanged(nameof(AnnotationText));
            RaisePropertyChanged(nameof(DisplayTitle));
            if (!IsAnnotationEditing) RaisePropertyChanged(nameof(AnnotationData));
        }

        internal void MoveAnnotation(Point2D location)
        {
            if (MeasurementType != MeasurementType.Annotation || _annotationData is null) throw new InvalidOperationException("Only complete annotations can be moved.");
            var updated = new AnnotationMeasurementData { Version = _annotationData.Version, Location = location, Text = _annotationData.Text }.CreateValidatedCopy();
            _annotationData = updated;
            Touch();
            RaiseAnnotationPropertiesChanged();
            if (!IsAnnotationEditing) RaisePropertyChanged(nameof(AnnotationData));
        }

        /// <summary>Creates a complete annotation that can enter the existing measurement session pipeline.</summary>
        public static ViewportMeasurementViewModel CreateNewAnnotation(Point2D location, string text) => CreateAnnotation(Guid.NewGuid(), new AnnotationMeasurementData { Location = location, Text = text }, null, null, DateTime.UtcNow, null);

        /// <summary>Rehydrates an annotation without registering a new session change.</summary>
        public static ViewportMeasurementViewModel CreateLoadedAnnotation(Guid entityId, AnnotationMeasurementData data, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc) => CreateAnnotation(entityId, data, title, description, createdAtUtc, modifiedAtUtc);

        private void EndAnnotationEdit()
        {
            _annotationEditSnapshot = null;
            IsAnnotationEditing = false;
        }

        private void RaiseAnnotationPropertiesChanged()
        {
            RaisePropertyChanged(nameof(AnnotationImageX));
            RaisePropertyChanged(nameof(AnnotationImageY));
            RaisePropertyChanged(nameof(AnnotationText));
        }

        private string GetAnnotationDisplayTitle()
        {
            string firstLine = AnnotationText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? string.Empty;
            if (firstLine.Length <= 80) return firstLine;
            return $"{firstLine[..77]}...";
        }

        private static ViewportMeasurementViewModel CreateAnnotation(Guid entityId, AnnotationMeasurementData data, string? title, string? description, DateTime createdAtUtc, DateTime? modifiedAtUtc)
        {
            ArgumentNullException.ThrowIfNull(data);
            AnnotationMeasurementData validated = data.CreateValidatedCopy();
            var measurement = new ViewportMeasurementViewModel(entityId, MeasurementType.Annotation, validated.Location, createdAtUtc, modifiedAtUtc) { _annotationData = validated, _title = title, _description = description };
            return measurement;
        }
    }
}
