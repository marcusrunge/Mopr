using System.Windows;
using MarcusRunge.Mopr.Workbench.Research.Visualization.ViewModels;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Behaviors;

public static class WindowLifecycleBehavior
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(WindowLifecycleBehavior), new PropertyMetadata(false, OnEnabledChanged));

    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);
    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);

    private static void OnEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is not Window window) return;
        if ((bool)args.NewValue)
        {
            window.Loaded += OnLoaded;
        }
        else
        {
            window.Loaded -= OnLoaded;
            window.Closed -= OnClosed;
        }
    }

    private static void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is not Window window) return;
        window.Loaded -= OnLoaded;
        window.Closed += OnClosed;
        if (window.DataContext is VisualizationViewModel viewModel && viewModel.DisplayGeometry is null)
            viewModel.LoadCommand.Execute(null);
    }

    private static void OnClosed(object? sender, EventArgs args)
    {
        if (sender is not Window window) return;
        window.Loaded -= OnLoaded;
        window.Closed -= OnClosed;
        if (window.DataContext is VisualizationViewModel viewModel)
        {
            // Helix's viewport Loaded handler registers its host cleanup before this parent Loaded handler.
            viewModel.BeginShutdown();
            viewModel.Dispose();
        }
    }
}
