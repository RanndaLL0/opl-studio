using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PS2IsoManager.Views;

public partial class ImportDialog : Window
{
    public ImportDialog() => InitializeComponent();
    private void CancelClick(object? sender, RoutedEventArgs e) => Close(false);
    private void AcceptClick(object? sender, RoutedEventArgs e) => Close(true);
}
