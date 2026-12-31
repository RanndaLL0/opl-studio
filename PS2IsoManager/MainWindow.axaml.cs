using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using System.IO;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PS2IsoManager.Services;
using PS2IsoManager.ViewModels;

namespace PS2IsoManager;

public partial class MainWindow : Window
{
    private static readonly Geometry MaximizeGeometry = Geometry.Parse("M0.5,0.5 H9.5 V9.5 H0.5 Z");
    private static readonly Geometry RestoreGeometry = Geometry.Parse("M0.5,2.5 H7.5 V9.5 H0.5 Z M2.5,2.5 V0.5 H9.5 V7.5 H7.5");

    public MainWindow()
    {
        InitializeComponent();
        Opened += async (_, _) => await ViewModel.Restore();
        Closing += (_, e) => { if (ViewModel.IsBusy) e.Cancel = true; };
        Closed += (_, _) => { _timer.Stop(); ViewModel.Dispose(); };
        _timer.Tick += (_, _) => DetectDrives();
        _timer.Start();
        DetectDrives();

        AddHandler(DragDrop.DragOverEvent, Window_DragOver);
        AddHandler(DragDrop.DropEvent, Window_Drop);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == WindowStateProperty)
        {
            bool maximized = WindowState is WindowState.Maximized or WindowState.FullScreen;
            MaxIcon.Data = maximized ? RestoreGeometry : MaximizeGeometry;
            RootBorder.CornerRadius = new CornerRadius(maximized ? 0 : 8);
            ResizeHandles.IsVisible = !maximized;
        }
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

        if (e.ClickCount == 2)
            ToggleMaximize();
        else
            BeginMoveDrag(e);
    }

    private void ResizeHandle_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

        if (sender is Control { Tag: string tag } && Enum.TryParse<WindowEdge>(tag, out var edge))
        {
            BeginResizeDrag(edge, e);
            e.Handled = true;
        }
    }

    private void MinimizeButton_Click(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeButton_Click(object? sender, RoutedEventArgs e)
    {
        ToggleMaximize();
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void CloseButton_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ThemeMenuItem_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && Enum.TryParse<AppTheme>(tag, out var theme))
            ThemeManager.ApplyTheme(theme);
    }

    private static string[] GetDroppedIsoPaths(DragEventArgs e)
    {
        return e.DataTransfer.TryGetFiles()?
            .Select(f => f.TryGetLocalPath())
            .OfType<string>()
            .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".iso" or ".zso")
            .ToArray() ?? [];
    }

    private void Window_DragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = GetDroppedIsoPaths(e).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void Window_Drop(object? sender, DragEventArgs e)
    {
        var files = GetDroppedIsoPaths(e);

        var vm = DataContext as MainViewModel;
        if (vm == null || string.IsNullOrEmpty(vm.UsbPath)) return;

        await vm.Drop(files);
    }

    private MainViewModel ViewModel => (MainViewModel)DataContext!;
    private readonly Avalonia.Threading.DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(4) };
    private string[] _drives = [];
    private void DetectDrives()
    {
        if (ViewModel.IsBusy) return;
        string[] drives;
        try
        {
            drives = DriveInfo.GetDrives().Where(d => d.Name.StartsWith("/run/media/") ||
                d.Name.StartsWith("/media/") || OperatingSystem.IsWindows() && d.DriveType == DriveType.Removable)
                .Select(d => d.Name).Order().ToArray();
        }
        catch (IOException) { return; }
        if (_drives.SequenceEqual(drives)) return;
        _drives = drives;
        Devices.Children.Clear();
        foreach (var root in drives)
        {
            var button = new Button { Content = Path.GetFileName(root.TrimEnd('/')), MaxWidth = 175 };
            button.Classes.Add("nav");
            ToolTip.SetTip(button, root);
            button.Click += async (_, _) => await ViewModel.OpenFolder(root);
            Devices.Children.Add(button);
        }
    }

    private async void ShowAbout(object? sender, RoutedEventArgs e)
    {
        await Views.MessageDialog.ShowAsync("OPL Studio " + Program.Version,
            Language.L("Gerenciador de bibliotecas para Open PS2 Loader no Linux.",
                       "Library manager for Open PS2 Loader on Linux.") +
            "\n\n" + Language.L("Projeto independente de RanndaLL0, baseado no PS2 ISO Manager de Imad Ali Mahović. Licença MIT.",
                                   "Independent project by RanndaLL0, based on PS2 ISO Manager by Imad Ali Mahović. MIT license.") +
            "\n\nhttps://ranndall0.github.io/opl-studio/\nhttps://github.com/RanndaLL0/opl-studio");
    }

    private void SwitchLanguage(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.IsBusy || Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime app) return;
        Language.Toggle();
        var next = new MainWindow { Position = Position, Width = Width, Height = Height, WindowState = WindowState };
        app.MainWindow = next;
        next.Show();
        Close();
    }

    private void ToggleLayout(object? sender, RoutedEventArgs e) => ViewModel.Tiles = !ViewModel.Tiles;
}
