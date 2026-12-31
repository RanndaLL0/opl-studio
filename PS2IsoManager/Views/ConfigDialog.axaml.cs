using Avalonia.Controls;
using Avalonia.Interactivity;
using PS2IsoManager.Services;

namespace PS2IsoManager.Views;

public partial class ConfigDialog : Window
{
    public ConfigDialog() => InitializeComponent();
    public ConfigDialog(GameConfig config) : this()
    {
        Filename.Text = $"CFG/{config.Id}.cfg";
        Editor.Text = config.Original ?? "";
    }

    private void SaveClick(object? sender, RoutedEventArgs e) => Close(Editor.Text);
    private void CancelClick(object? sender, RoutedEventArgs e) => Close();
}
