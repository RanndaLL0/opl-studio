using Avalonia;
using System.Reflection;

namespace PS2IsoManager;

internal static class Program
{
    public static string Version => typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--version"])
        {
            Console.WriteLine($"OPL Studio {Version}");
            return 0;
        }
        if (args is ["--check", var root])
        {
            try
            {
                var library = Services.LibraryService.Scan(root, true);
                Console.WriteLine(library.Report);
                return library.Problems.Count == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 2;
            }
        }
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            // Matches StartupWMClass in the .desktop file so the launcher icon groups correctly
            .With(new X11PlatformOptions { WmClass = "opl-studio" })
            .LogToTrace();
}
