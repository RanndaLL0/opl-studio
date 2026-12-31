using Avalonia.Media.Imaging;
using PS2IsoManager.Models;
using PS2IsoManager.Services;

namespace PS2IsoManager.ViewModels;

public sealed class GameEntryViewModel(GameEntry model, bool favorite = false) : ViewModelBase, IDisposable
{
    public GameEntry Model { get; } = model;
    public string DisplayName => Model.DisplayName;
    public string GameId => Model.GameId;
    public MediaType Media => Model.Media;
    public byte ChunkCount => Model.ChunkCount;
    public bool IsDirectIso => Model.Direct;
    public string Format => Model.Format;
    public string FileSize => Language.Size(Model.Size);
    public string? CoverPath => Model.Cover;
    public string CrcHex => OplCrc32.ComputeHex(DisplayName);
    public string Subtitle => $"{GameId}    /    {Media}    /    {Model.Region}";
    public string Info => IsDirectIso ? Format : $"{ChunkCount} × UL";
    public string ExportLabel => Model.Source == GameSource.Iso
        ? Language.L("Exportar ZSO", "Export ZSO") : Language.L("Exportar ISO", "Export ISO");
    public string Issues => string.Join("\n", Model.Issues);
    public bool HasIssues => Model.Issues.Count != 0;
    public bool Favorite { get; } = favorite;
    public string Star => Favorite ? "★" : "☆";

    private Bitmap? _thumbnail;
    private bool _loaded;
    public Bitmap? CoverImage
    {
        get
        {
            if (!_loaded)
            {
                _loaded = true;
                _thumbnail = LoadCover(124);
            }
            return _thumbnail;
        }
    }
    public Bitmap? LoadCover(int width)
    {
        if (CoverPath == null) return null;
        try
        {
            using var stream = File.OpenRead(CoverPath);
            return Bitmap.DecodeToWidth(stream, width);
        }
        catch { return null; }
    }
    public void Dispose() => _thumbnail?.Dispose();
}
