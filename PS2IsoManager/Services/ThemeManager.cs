using System.IO;
using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;

namespace PS2IsoManager.Services;

public enum AppTheme
{
    OplDark,
    Midnight,
    Light,
    Cosmic
}

public static class ThemeManager
{
    private static readonly string SettingsDir = Language.SettingsDir;

    private static readonly string ThemeSettingsPath = Path.Combine(SettingsDir, "theme.txt");

    private static readonly Uri BaseUri = new("avares://PS2IsoManager/");

    public static AppTheme CurrentTheme { get; private set; } = AppTheme.OplDark;

    public static void ApplyTheme(AppTheme theme)
    {
        CurrentTheme = theme;

        var app = Application.Current!;
        var dicts = app.Resources.MergedDictionaries;
        dicts.Clear();

        string colorFile = theme switch
        {
            AppTheme.OplDark  => "Resources/Themes/Colors/OplDarkColors.axaml",
            AppTheme.Midnight => "Resources/Themes/Colors/MidnightColors.axaml",
            AppTheme.Light    => "Resources/Themes/Colors/LightColors.axaml",
            AppTheme.Cosmic   => "Resources/Themes/Colors/CosmicColors.axaml",
            _ => "Resources/Themes/Colors/OplDarkColors.axaml"
        };

        dicts.Add(new ResourceInclude(BaseUri) { Source = new Uri(colorFile, UriKind.Relative) });

        // Keep the built-in Fluent controls (scrollbars, menus, dialogs) in step with the palette
        app.RequestedThemeVariant = theme == AppTheme.Light ? ThemeVariant.Light : ThemeVariant.Dark;

        SaveTheme(theme);
    }

    public static AppTheme LoadSavedTheme()
    {
        try
        {
            if (File.Exists(ThemeSettingsPath))
            {
                string value = File.ReadAllText(ThemeSettingsPath).Trim();
                if (Enum.TryParse<AppTheme>(value, out var theme))
                    return theme;
            }
        }
        catch { }
        return AppTheme.OplDark;
    }

    private static void SaveTheme(AppTheme theme)
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            File.WriteAllText(ThemeSettingsPath, theme.ToString());
        }
        catch { }
    }
}
