using System.Windows;
using System.Windows.Input;
using MarcusRunge.Mopr.Workbench.Research.Visualization.ViewModels;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Behaviors;

public static class WindowCameraShortcutBehavior
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(WindowCameraShortcutBehavior), new PropertyMetadata(false, OnEnabledChanged));

    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);
    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);

    private static void OnEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is not Window window) return;
        if ((bool)args.NewValue) window.PreviewKeyDown += OnPreviewKeyDown;
        else window.PreviewKeyDown -= OnPreviewKeyDown;
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs args)
    {
        if (args.Handled || Keyboard.Modifiers != ModifierKeys.None || sender is not Window { DataContext: VisualizationViewModel viewModel }) return;
        var command = args.Key switch
        {
            Key.F => viewModel.FitShortcutCommand,
            Key.R => viewModel.ResetShortcutCommand,
            _ => null
        };
        if (command?.CanExecute(null) != true) return;
        command.Execute(null);
        args.Handled = true;
    }
}

