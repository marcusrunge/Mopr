using System.Windows;
using HelixToolkit.SharpDX.Utilities;
using HelixToolkit.Wpf.SharpDX;
using MarcusRunge.Mopr.Workbench.Research.Visualization.ViewModels;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Behaviors;

public static class ViewportBehavior
{
    public static readonly DependencyProperty TrackViewportProperty = DependencyProperty.RegisterAttached(
        "TrackViewport", typeof(bool), typeof(ViewportBehavior), new PropertyMetadata(false, OnTrackViewportChanged));

    public static void SetTrackViewport(DependencyObject element, bool value) => element.SetValue(TrackViewportProperty, value);
    public static bool GetTrackViewport(DependencyObject element) => (bool)element.GetValue(TrackViewportProperty);

    private static void OnTrackViewportChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is not FrameworkElement element) return;
        if ((bool)args.NewValue)
        {
            element.Loaded += OnLoaded;
            element.SizeChanged += OnSizeChanged;
            element.DataContextChanged += OnDataContextChanged;
            if (element is Viewport3DX viewport) viewport.RenderExceptionOccurred += HandleRenderException;
            UpdateAspectRatio(element);
        }
        else
        {
            element.Loaded -= OnLoaded;
            element.SizeChanged -= OnSizeChanged;
            element.DataContextChanged -= OnDataContextChanged;
            if (element is Viewport3DX viewport) viewport.RenderExceptionOccurred -= HandleRenderException;
        }
    }

    private static void OnLoaded(object sender, RoutedEventArgs args) => UpdateAspectRatio((FrameworkElement)sender);
    private static void OnSizeChanged(object sender, SizeChangedEventArgs args) => UpdateAspectRatio((FrameworkElement)sender);
    private static void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs args) => UpdateAspectRatio((FrameworkElement)sender);

    internal static void HandleRenderException(object? sender, RelayExceptionEventArgs args)
    {
        if (sender is not Viewport3DX viewport || viewport.DataContext is not VisualizationViewModel viewModel) return;
        if (viewport.Dispatcher.CheckAccess())
            viewModel.ReportRenderingError(args.Exception);
        else if (!viewport.Dispatcher.HasShutdownStarted && !viewport.Dispatcher.HasShutdownFinished)
            _ = viewport.Dispatcher.BeginInvoke(new Action(() => viewModel.ReportRenderingError(args.Exception)));
        args.Handled = true;
    }

    private static void UpdateAspectRatio(FrameworkElement element)
    {
        if (element.DataContext is not VisualizationViewModel viewModel || element.ActualHeight <= 0 || element.ActualWidth <= 0) return;
        viewModel.ViewportAspectRatio = element.ActualWidth / element.ActualHeight;
    }
}
