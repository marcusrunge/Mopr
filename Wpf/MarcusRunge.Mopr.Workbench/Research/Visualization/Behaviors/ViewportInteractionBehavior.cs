using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using HelixToolkit.Wpf.SharpDX;
using MarcusRunge.Mopr.Workbench.Research.Visualization.ViewModels;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Behaviors;

public static class ViewportInteractionBehavior
{
    private static readonly ConditionalWeakTable<Viewport3DX, OriginalBindings> PreviousBindings = new();

    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(ViewportInteractionBehavior), new PropertyMetadata(false, OnEnabledChanged));

    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);
    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);

    private static void OnEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is not Viewport3DX viewport) return;
        if ((bool)args.NewValue)
        {
            PreviousBindings.Add(viewport, new OriginalBindings(viewport.InputBindings.Cast<InputBinding>().ToArray()));
            viewport.InputBindings.Clear();
            viewport.InputBindings.Add(new MouseBinding(ViewportCommands.Rotate, new MouseGesture(MouseAction.LeftClick)));
            viewport.InputBindings.Add(new MouseBinding(ViewportCommands.Pan, new MouseGesture(MouseAction.MiddleClick)));
            viewport.PreviewMouseDown += OnPreviewMouseDown;
        }
        else
        {
            viewport.PreviewMouseDown -= OnPreviewMouseDown;
            viewport.InputBindings.Clear();
            if (PreviousBindings.TryGetValue(viewport, out var originalBindings))
            {
                foreach (var binding in originalBindings.Bindings) viewport.InputBindings.Add(binding);
                PreviousBindings.Remove(viewport);
            }
        }
    }

    private static void OnPreviewMouseDown(object sender, MouseButtonEventArgs args)
    {
        if (args.ChangedButton != MouseButton.Left || args.ClickCount != 2 || sender is not Viewport3DX viewport) return;
        if (viewport.DataContext is VisualizationViewModel viewModel && viewModel.FitToModelCommand.CanExecute(null))
            viewModel.FitToModelCommand.Execute(null);
        args.Handled = true;
    }

    private sealed record OriginalBindings(InputBinding[] Bindings);
}
