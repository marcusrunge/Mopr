using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Review;
using MarcusRunge.Mopr.Workbench.Services.Review.Contracts;
using System.Collections.ObjectModel;
using Prism.Commands;
using Prism.Dialogs;
using Prism.Mvvm;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed class ReviewCreateDialogViewModel(IReview review) : BindableBase, IDialogAware
    {
        public const string CommentParameterName = "Comment";
        public const string AssignedUserIdParameterName = "AssignedUserId";
        public const string FrameParameterName = "Frame";
        public const string SeriesParameterName = "Series";
        public const string StudyParameterName = "Study";
        public const string SubjectParameterName = "Subject";
        private DelegateCommand? _cancelCommand, _createCommand;
        private string _comment = string.Empty, _series = string.Empty, _study = string.Empty, _subject = string.Empty;
        private int _frame;
        private ReviewUserOption? _selectedAssignee;
        private readonly IReviewService _reviewService = review?.ReviewService ?? throw new InvalidOperationException("The review service is not available.");

        public ObservableCollection<ReviewUserOption> ActiveUsers { get; } = [];
        public DialogCloseListener RequestClose { get; }
        public DelegateCommand CancelCommand => _cancelCommand ??= new DelegateCommand(() => RequestClose.Invoke(ButtonResult.Cancel));
        public DelegateCommand CreateCommand => _createCommand ??= new DelegateCommand(Create, () => !string.IsNullOrWhiteSpace(Comment) && SelectedAssignee is not null).ObservesProperty(() => Comment);
        public string Title => Resources.ReviewCreate_Title;
        public string Comment { get => _comment; set => SetProperty(ref _comment, value ?? string.Empty); }
        public int Frame { get => _frame; private set => SetProperty(ref _frame, value); }
        public string Series { get => _series; private set => SetProperty(ref _series, value); }
        public string Study { get => _study; private set => SetProperty(ref _study, value); }
        public string Subject { get => _subject; private set => SetProperty(ref _subject, value); }
        public ReviewUserOption? SelectedAssignee { get => _selectedAssignee; set { if (SetProperty(ref _selectedAssignee, value)) CreateCommand.RaiseCanExecuteChanged(); } }

        public bool CanCloseDialog() => true;
        public void OnDialogClosed() { }
        public async void OnDialogOpened(IDialogParameters parameters)
        {
            Subject = parameters.GetValue<string>(SubjectParameterName) ?? string.Empty;
            Study = parameters.GetValue<string>(StudyParameterName) ?? string.Empty;
            Series = parameters.GetValue<string>(SeriesParameterName) ?? string.Empty;
            Frame = parameters.GetValue<int>(FrameParameterName);
            foreach (ReviewUserOption user in await _reviewService.GetActiveUsersAsync(CancellationToken.None)) ActiveUsers.Add(user);
            SelectedAssignee = ActiveUsers.FirstOrDefault();
        }
        private void Create() => RequestClose.Invoke(new DialogParameters { { CommentParameterName, Comment.Trim() }, { AssignedUserIdParameterName, SelectedAssignee!.UserId } }, ButtonResult.OK);
    }
}
