using Avalonia.Controls;
using static PS2IsoManager.Services.Language;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace PS2IsoManager.Views;

/// <summary>
/// Themed replacement for MessageBox and the text input prompt.
/// </summary>
public partial class MessageDialog : Window
{
    private bool _accepted;

    public MessageDialog()
    {
        InitializeComponent();
    }

    private MessageDialog(string title, string message, string okText, string? cancelText) : this()
    {
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        OkButton.Content = okText;
        CancelButton.Content = cancelText;
        CancelButton.IsVisible = cancelText != null;
        Opened += (_, _) => { if (cancelText != null) CancelButton.Focus(); else OkButton.Focus(); };
    }

    /// <summary>Shows an informational message with a single OK button.</summary>
    public static async Task ShowAsync(string title, string message)
    {
        await new MessageDialog(title, message, "OK", null).ShowModalAsync();
    }

    /// <summary>Asks a yes/no question; returns true when the user chose Yes.</summary>
    public static async Task<bool> ConfirmAsync(string title, string message)
    {
        var dlg = new MessageDialog(title, message, L("Confirmar", "Confirm"), L("Cancelar", "Cancel"));
        await dlg.ShowModalAsync();
        return dlg._accepted;
    }

    /// <summary>Prompts for a line of text; returns null when cancelled.</summary>
    public static async Task<string?> PromptAsync(string title, string message, string defaultValue = "")
    {
        var dlg = new MessageDialog(title, message, "OK", L("Cancelar", "Cancel"));
        dlg.InputBox.IsVisible = true;
        dlg.InputBox.Text = defaultValue;
        dlg.Opened += (_, _) =>
        {
            dlg.InputBox.Focus();
            dlg.InputBox.SelectAll();
        };
        await dlg.ShowModalAsync();
        return dlg._accepted ? dlg.InputBox.Text ?? string.Empty : null;
    }

    private Task ShowModalAsync()
    {
        var owner = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (owner == null || !owner.IsVisible)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var tcs = new TaskCompletionSource();
            Closed += (_, _) => tcs.TrySetResult();
            Show();
            return tcs.Task;
        }
        return ShowDialog(owner);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Enter && !CancelButton.IsFocused)
        {
            Accept();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void Accept()
    {
        _accepted = true;
        Close();
    }

    private void OkButton_Click(object? sender, RoutedEventArgs e) => Accept();

    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Close();
}
