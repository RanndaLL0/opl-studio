using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace PS2IsoManager.Views;

public partial class ProgressDialog : Window
{
    private readonly CancellationTokenSource _cts = new();

    public ProgressDialog()
    {
        InitializeComponent();
        Closing += (_, args) =>
        {
            if (_finished) return;
            args.Cancel = true;
            Cancel();
        };
    }

    public CancellationToken CancellationToken => _cts.Token;

    public void UpdateProgress(double fraction)
    {
        Dispatcher.UIThread.Post(() =>
        {
            int pct = (int)(fraction * 100);
            Progress.Value = pct;
            PercentText.Text = $"{pct}%";
        });
    }

    public void SetMessage(string message)
    {
        Dispatcher.UIThread.Post(() => MessageText.Text = message);
    }

    private bool _finished;
    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Cancel();
    private void Cancel()
    {
        _cts.Cancel();
        CancelButton.IsEnabled = false;
        CancelButton.Content = Services.Language.L("Cancelando…", "Cancelling…");
    }

    /// <summary>
    /// Closes the dialog; the ShowDialog result is true unless the user cancelled.
    /// </summary>
    public void CloseDialog()
    {
        _finished = true;
        Close(!_cts.IsCancellationRequested);
    }
}
