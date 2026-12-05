using MarcusRunge.Mopr.Workbench.Modules.Review.Contracts;
using MarcusRunge.Mopr.Workbench.Modules.Review.ViewModels;
using MarcusRunge.Mopr.Workbench.Modules.Review.Views;
using System.Windows;

namespace MarcusRunge.Mopr.Workbench.Modules.Review.Services
{
    public sealed class ReviewWindowService : IReviewWindowService
    {
        private ReviewCenterWindow? _window;

        public void Show(Guid? reviewThreadId = null)
        {
            if (_window is null)
            {
                _window = new ReviewCenterWindow
                {
                    Owner = Application.Current.MainWindow
                };
                _window.Closed += OnWindowClosed;
            }

            if (!_window.IsVisible) _window.Show();
            if (_window.CenterView.DataContext is ReviewCenterViewModel viewModel) viewModel.SetRequestedReview(reviewThreadId);
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }

        private void OnWindowClosed(object? sender, EventArgs e)
        {
            if (_window is not null) _window.Closed -= OnWindowClosed;
            _window = null;
        }
    }
}
