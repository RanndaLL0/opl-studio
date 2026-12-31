using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using PS2IsoManager.Services;
using PS2IsoManager.ViewModels;
using PS2IsoManager.Views;
using Xunit;

namespace PS2IsoManager.Tests;

public static class IsolatedProfile
{
    [ModuleInitializer]
    public static void Setup()
    {
        var dir = Directory.CreateTempSubdirectory("opl-profile-");
        AppContext.SetData("PS2IsoManager.SettingsDirectory", dir.FullName);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => dir.Delete(true);
    }
}

public class InterfaceTests
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    [Fact]
    public async Task CanRenderLibraryFiltersAndReview()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(InterfaceTests));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        await session.Dispatch(async () =>
        {
            var root = Directory.CreateTempSubdirectory("opl-ui-");
            try
            {
                var library = root.CreateSubdirectory("OPL");
                var dvd = library.CreateSubdirectory("DVD");
                var names = new[] { "Circuito Solar", "Rally do Sertão", "Cidade da Chuva", "Horizonte Azul", "Vale da Lua", "Aventura no Mar" };
                for (int i = 0; i < names.Length; i++) LibraryTests.Image(dvd.FullName, names[i], $"SLUS_100.0{i}");
                if (Environment.GetEnvironmentVariable("OPL_DEMO_ART") is { } artwork)
                {
                    var art = library.CreateSubdirectory("ART");
                    foreach (var cover in Directory.EnumerateFiles(artwork, "*.png"))
                        File.Copy(cover, Path.Combine(art.FullName, Path.GetFileName(cover)));
                }
                var incoming = LibraryTests.Image(root.FullName);
                foreach (bool pt in new[] {true, false})
                {
                    if (Language.Portuguese != pt) Language.Toggle();
                    Language.Save("settings", "");
                    var window = new MainWindow();
                    window.Show();
                    var vm = (MainViewModel)window.DataContext!;
                    Capture(window, "empty");
                    await vm.OpenFolder(library.FullName);
                    Assert.Equal(6, vm.Games.Count);
                    vm.SelectedGame = vm.Games[0];
                    Capture(window, "library");
                    Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), b => b.Text == Language.L("Biblioteca", "Library"));
                    vm.Tiles = true;
                    Capture(window, "grid");
                    vm.Tiles = false;
                    foreach (var theme in Enum.GetValues<AppTheme>())
                    {
                        ThemeManager.ApplyTheme(theme);
                        Capture(window, theme.ToString());
                    }
                    ThemeManager.ApplyTheme(AppTheme.OplDark);
                    vm.Query = "100.01";
                    Assert.Single(vm.Games);
                    vm.FilterIndex = 2;
                    Assert.Empty(vm.Games);
                    var review = new ImportDialog {DataContext = new ImportPlan(LibraryService.Scan(library.FullName), [incoming])};
                    review.Show();
                    Capture(review, "review");
                    review.Close();
                    var config = new ConfigDialog(new GameConfig("SLUS_202.65", "Name=Demo"));
                    config.Show();
                    Capture(config, "cfg");
                    config.Close();
                    window.Close();
                }
                return true;
            }
            finally { root.Delete(true); }
        }, timeout.Token);
    }

    private static void Capture(Window window, string name)
    {
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("OPL_SCREENSHOTS") is { } dir)
            frame.Save(Path.Combine(dir, $"{name}-{Language.L("pt", "en")}.png"));
    }
}
