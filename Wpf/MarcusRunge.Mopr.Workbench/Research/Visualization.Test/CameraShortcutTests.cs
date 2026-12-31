using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using MarcusRunge.Mopr.Workbench.Research.Visualization.ViewModels;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Test;

public sealed class CameraShortcutTests
{
    [Fact]
    public Task MainWindowRoutesFitAndResetKeysToViewModelCommands() => DispatcherTest.RunAsync(async () =>
    {
        var window = new MainWindow();
        using var inputSource = new HwndSource(new HwndSourceParameters("Camera shortcut test"));
        using var viewModel = Assert.IsType<VisualizationViewModel>(window.DataContext);
        await viewModel.LoadAsync().WaitAsync(TestContext.Current.CancellationToken);

        var fit = new KeyEventArgs(Keyboard.PrimaryDevice, inputSource, 0, Key.F)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent
        };
        window.RaiseEvent(fit);
        Assert.True(fit.Handled);

        var reset = new KeyEventArgs(Keyboard.PrimaryDevice, inputSource, 0, Key.R)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent
        };
        window.RaiseEvent(reset);
        Assert.True(reset.Handled);

        window.Close();
    }, TestContext.Current.CancellationToken);
}
