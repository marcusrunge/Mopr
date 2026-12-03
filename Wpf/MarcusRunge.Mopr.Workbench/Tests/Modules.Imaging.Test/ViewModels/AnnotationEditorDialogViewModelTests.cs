using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels;
using Prism.Dialogs;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.ViewModels
{
    public sealed class AnnotationEditorDialogViewModelTests
    {
        [Fact]
        public void SaveCommand_Should_Require_NonEmpty_Text()
        {
            var viewModel = new AnnotationEditorDialogViewModel();

            Assert.False(viewModel.SaveCommand.CanExecute());
            viewModel.Text = "Review required";
            Assert.True(viewModel.SaveCommand.CanExecute());
            viewModel.Text = "   ";
            Assert.False(viewModel.SaveCommand.CanExecute());
        }

        [Fact]
        public void MaximumTextLength_Should_Use_Annotation_Contract()
        {
            var viewModel = new AnnotationEditorDialogViewModel();

            Assert.Equal(AnnotationMeasurementData.MaximumTextLength, viewModel.MaximumTextLength);
        }

        [Fact]
        public void OnDialogOpened_Should_Load_Existing_Text()
        {
            var viewModel = new AnnotationEditorDialogViewModel();
            var parameters = new DialogParameters { { AnnotationEditorDialogViewModel.TextParameterName, "Existing text" } };

            viewModel.OnDialogOpened(parameters);

            Assert.Equal("Existing text", viewModel.Text);
            Assert.True(viewModel.SaveCommand.CanExecute());
        }
    }
}
