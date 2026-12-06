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
                ConstrainToWorkArea(_window);
                _window.Closing += OnWindowClosing;
                _window.Closed += OnWindowClosed;
            }

            if (!_window.IsVisible) _window.Show();
            if (_window.CenterView.DataContext is ReviewCenterViewModel viewModel) viewModel.SetRequestedReview(reviewThreadId);
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }

        public void CloseAndActivateImaging()
        {
            _window?.Close();
            Application.Current.MainWindow?.Activate();
        }

        private static void ConstrainToWorkArea(Window window)
        {
            Rect workArea = SystemParameters.WorkArea;
            window.MaxWidth = workArea.Width; window.MaxHeight = workArea.Height;
            window.Width = Math.Min(window.Width, workArea.Width); window.Height = Math.Min(window.Height, workArea.Height);
            window.Left = Math.Max(workArea.Left, Math.Min(window.Left, workArea.Right - window.Width));
            window.Top = Math.Max(workArea.Top, Math.Min(window.Top, workArea.Bottom - window.Height));
        }

        private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_window?.CenterView.DataContext is not ReviewCenterViewModel { HasUnsavedDraft: true }) return;
            MessageBoxResult result = MessageBox.Show(_window, "Der begonnene Antworttext wurde noch nicht gesendet. Soll der Text verworfen und das Review Center geschlossen werden?", "Ungesendete Antwort", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            e.Cancel = result != MessageBoxResult.Yes;
        }

        private void OnWindowClosed(object? sender, EventArgs e)
        {
            if (_window is not null)
            {
                _window.Closing -= OnWindowClosing;
                _window.Closed -= OnWindowClosed;
            }
            _window = null;
        }
    }
}
