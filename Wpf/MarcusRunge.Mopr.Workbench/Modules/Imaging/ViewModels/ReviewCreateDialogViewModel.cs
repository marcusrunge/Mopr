using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using Prism.Commands;
using Prism.Dialogs;
using Prism.Mvvm;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed class ReviewCreateDialogViewModel : BindableBase, IDialogAware
    {
        public const string CommentParameterName = "Comment";
        public const string FrameParameterName = "Frame";
        public const string SeriesParameterName = "Series";
        public const string StudyParameterName = "Study";
        public const string SubjectParameterName = "Subject";
        private DelegateCommand? _cancelCommand, _createCommand;
        private string _comment = string.Empty, _series = string.Empty, _study = string.Empty, _subject = string.Empty;
        private int _frame;

        public DialogCloseListener RequestClose { get; }
        public DelegateCommand CancelCommand => _cancelCommand ??= new DelegateCommand(() => RequestClose.Invoke(ButtonResult.Cancel));
        public DelegateCommand CreateCommand => _createCommand ??= new DelegateCommand(Create, () => !string.IsNullOrWhiteSpace(Comment)).ObservesProperty(() => Comment);
        public string Title => Resources.ReviewCreate_Title;
        public string Comment { get => _comment; set => SetProperty(ref _comment, value ?? string.Empty); }
        public int Frame { get => _frame; private set => SetProperty(ref _frame, value); }
        public string Series { get => _series; private set => SetProperty(ref _series, value); }
        public string Study { get => _study; private set => SetProperty(ref _study, value); }
        public string Subject { get => _subject; private set => SetProperty(ref _subject, value); }

        public bool CanCloseDialog() => true;
        public void OnDialogClosed() { }
        public void OnDialogOpened(IDialogParameters parameters)
        {
            Subject = parameters.GetValue<string>(SubjectParameterName) ?? string.Empty;
            Study = parameters.GetValue<string>(StudyParameterName) ?? string.Empty;
            Series = parameters.GetValue<string>(SeriesParameterName) ?? string.Empty;
            Frame = parameters.GetValue<int>(FrameParameterName);
        }
        private void Create() => RequestClose.Invoke(new DialogParameters { { CommentParameterName, Comment.Trim() } }, ButtonResult.OK);
    }
}
