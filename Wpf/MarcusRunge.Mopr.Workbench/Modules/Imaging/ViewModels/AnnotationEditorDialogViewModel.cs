using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using Prism.Commands;
using Prism.Dialogs;
using Prism.Mvvm;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed class AnnotationEditorDialogViewModel : BindableBase, IDialogAware
    {
        public const string TextParameterName = "Text";
        private DelegateCommand? _cancelCommand, _saveCommand;
        private string _text = string.Empty;

        public DialogCloseListener RequestClose { get; }
        public DelegateCommand CancelCommand => _cancelCommand ??= new DelegateCommand(() => RequestClose.Invoke(ButtonResult.Cancel));
        public int MaximumTextLength => AnnotationMeasurementData.MaximumTextLength;
        public DelegateCommand SaveCommand => _saveCommand ??= new DelegateCommand(Save, CanSave).ObservesProperty(() => Text);

        public string Text
        {
            get => _text;
            set => SetText(value);
        }

        public string Title => Resources.AnnotationEditor_Title;
        public bool CanCloseDialog() => true;
        public void OnDialogClosed() { }
        public void OnDialogOpened(IDialogParameters parameters) => Text = parameters.TryGetValue(TextParameterName, out string? text) ? text ?? string.Empty : string.Empty;

        private bool CanSave() => !string.IsNullOrWhiteSpace(Text) && Text.Trim().Length <= MaximumTextLength;

        private void Save()
        {
            var parameters = new DialogParameters { { TextParameterName, Text } };
            RequestClose.Invoke(parameters, ButtonResult.OK);
        }

        private void SetText(string? value)
        {
            string normalized = value ?? string.Empty;
            if (SetProperty(ref _text, normalized)) SaveCommand.RaiseCanExecuteChanged();
        }
    }
}
