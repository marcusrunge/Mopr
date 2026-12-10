using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MarcusRunge.Mopr.Workbench.Behaviors;

/// <summary>
/// Executes a command when a ComboBox selection changes without moving interaction logic into code-behind.
/// </summary>
public static class ComboBoxSelectionCommandBehavior
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached("Command", typeof(ICommand), typeof(ComboBoxSelectionCommandBehavior), new PropertyMetadata(null, OnCommandChanged));

    public static ICommand? GetCommand(DependencyObject target) => (ICommand?)target.GetValue(CommandProperty);
    public static void SetCommand(DependencyObject target, ICommand? value) => target.SetValue(CommandProperty, value);

    private static void OnCommandChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not ComboBox comboBox) return;
        if (e.OldValue is not null) comboBox.SelectionChanged -= OnSelectionChanged;
        if (e.NewValue is not null) comboBox.SelectionChanged += OnSelectionChanged;
    }

    private static void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ComboBox comboBox) return;
        var command = GetCommand(comboBox);
        if (command?.CanExecute(comboBox.SelectedItem) == true) command.Execute(comboBox.SelectedItem);
    }
}
