using System.Windows;
using System.Windows.Controls;

namespace MarcusRunge.Mopr.Workbench.Modules.Review.Behaviors
{
    public static class ListBoxScrollSelectionIntoViewBehavior
    {
        public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(ListBoxScrollSelectionIntoViewBehavior), new PropertyMetadata(false, OnIsEnabledChanged));

        public static bool GetIsEnabled(DependencyObject value) => (bool)value.GetValue(IsEnabledProperty);
        public static void SetIsEnabled(DependencyObject value, bool enabled) => value.SetValue(IsEnabledProperty, enabled);

        private static void OnIsEnabledChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
        {
            if (dependencyObject is not ListBox listBox) return;
            listBox.SelectionChanged -= OnSelectionChanged;
            if (args.NewValue is true) listBox.SelectionChanged += OnSelectionChanged;
        }

        private static void OnSelectionChanged(object sender, SelectionChangedEventArgs args)
        {
            if (sender is ListBox { SelectedItem: not null } listBox) listBox.Dispatcher.BeginInvoke(() => listBox.ScrollIntoView(listBox.SelectedItem));
        }
    }
}
