using MarcusRunge.Mopr.Workbench.Modules.Imaging.Properties;
using Prism.Commands;
using Prism.Dialogs;
using Prism.Mvvm;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;

/// <summary>
/// Confirms that only the selected measurement will be persisted before creating a review.
/// </summary>
public sealed class ReviewMeasurementSaveDialogViewModel : BindableBase, IDialogAware
{
    public const string SubjectParameterName = "Subject";
    private string _subject = string.Empty;

    public DialogCloseListener RequestClose { get; }
    public string Title => Resources.ResourceManager.GetString("ReviewMeasurementSave_Title") ?? string.Empty;
    public string Subject { get => _subject; private set => SetProperty(ref _subject, value); }
    public DelegateCommand SaveCommand => new(() => RequestClose.Invoke(new DialogParameters(), ButtonResult.OK));
    public DelegateCommand CancelCommand => new(() => RequestClose.Invoke(new DialogParameters(), ButtonResult.Cancel));
    public bool CanCloseDialog() => true;
    public void OnDialogClosed() { }
    public void OnDialogOpened(IDialogParameters parameters) => Subject = parameters.TryGetValue(SubjectParameterName, out string? subject) ? subject ?? string.Empty : string.Empty;
}
