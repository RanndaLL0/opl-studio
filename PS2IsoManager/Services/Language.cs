using System.Globalization;
using Avalonia.Markup.Xaml;

namespace PS2IsoManager.Services;

public static class Language
{
    public static readonly string SettingsDir = AppContext.GetData("PS2IsoManager.SettingsDirectory") as string ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PS2IsoManager");
    public static bool Portuguese { get; private set; } = Read("language") switch
    {
        "en" => false,
        "pt" => true,
        _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "en"
    };

    public static string L(string pt, string en) => Portuguese ? pt : en;
    public static string GamesLabel(int count) => count == 1 ? L("jogo", "game") : L("jogos", "games");
    public static string IssuesLabel(int count) => count == 1 ? L("alerta", "issue") : L("alertas", "issues");
    public static void Toggle()
    {
        Portuguese = !Portuguese;
        Save("language", Portuguese ? "pt" : "en");
    }

    public static string Read(string key)
    {
        try { return File.ReadAllText(Path.Combine(SettingsDir, key + ".txt")).Trim(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ""; }
    }

    public static void Save(string key, string value)
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            File.WriteAllText(Path.Combine(SettingsDir, key + ".txt"), value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine(ex.Message);
        }
    }

    public static string Size(long bytes)
    {
        var culture = CultureInfo.GetCultureInfo(Portuguese ? "pt-BR" : "en-US");
        if (bytes < 1024) return $"{bytes} B";
        var unit = bytes >= 1L << 30 ? 3 : bytes >= 1L << 20 ? 2 : 1;
        return (bytes / Math.Pow(1024, unit)).ToString("0.##", culture) + " " + new[] { "", "KiB", "MiB", "GiB" }[unit];
    }
}

public sealed class TrExtension(string pt, string en) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider provider) => Language.L(pt, en);
}
