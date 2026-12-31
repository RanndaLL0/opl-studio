using PS2IsoManager.Models;
using PS2IsoManager.Services;
using static PS2IsoManager.Services.Language;

namespace PS2IsoManager.ViewModels;

public sealed class ImportItem : ViewModelBase
{
    public string SourcePath { get; }
    public string Name => Path.GetFileName(SourcePath);
    public long Length { get; }
    public bool Zso => Path.GetExtension(Name).Equals(".zso", StringComparison.OrdinalIgnoreCase);
    public bool Split { get; set; }
    public string SizeText => Size(Length);
    private bool _include;
    private string _title;
    private string _id;
    private int _media;
    private string _action = "";
    public bool Include { get => _include; set => SetProperty(ref _include, value); }
    public string Title { get => _title; set => SetProperty(ref _title, value ?? ""); }
    public string Id { get => _id; set => SetProperty(ref _id, (value ?? "").ToUpperInvariant()); }
    public int MediaIndex { get => _media; set => SetProperty(ref _media, value); }
    public string Action { get => _action; set => SetProperty(ref _action, value); }
    public bool Valid { get; set; }
    public bool Identified { get; }
    public bool Unreadable { get; }
    public ImportItem(string path, StorageTarget target, HashSet<string> ids)
    {
        SourcePath = path;
        _title = Path.GetFileNameWithoutExtension(path);
        _id = "";
        try
        {
            Length = new FileInfo(path).Length;
            var (id, title) = LibraryService.ParseName(path);
            var internalId = Iso9660Reader.ExtractGameId(path);
            Identified = internalId != null;
            _id = internalId ?? id ?? "";
            Split = !Zso && target.Split(Length, CopyMode.Auto);
            _title = GameFiles.Suggest(title, Split);
            _media = Iso9660Reader.DetectMediaType(path) == MediaType.CD ? 0 : 1;
            _include = Identified && ids.Add(_id);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Unreadable = true;
        }
    }
    public GameEntry Entry() => new()
    {
        GameId = Id,
        DisplayName = Title,
        Size = Length,
        Media = MediaIndex == 0 ? MediaType.CD : MediaType.DVD,
        Source = Zso ? GameSource.Zso : Split ? GameSource.UlCfg : GameSource.Iso
    };
}

public sealed class ImportPlan : ViewModelBase
{
    private readonly Library _library;
    public List<ImportItem> Items { get; }
    public string[] Modes => [L("Automático", "Automatic"), "FAT32", L("ISO direta", "Direct ISO"), "USBExtreme"];
    public string Target => $"{_library.Target.Format}   {_library.Target.Root}";
    public bool Verify { get; set; } = true;
    private int _mode;
    public int Mode { get => _mode; set { if (SetProperty(ref _mode, value)) Recalculate(); } }
    private bool _ready;
    public bool Ready { get => _ready; private set => SetProperty(ref _ready, value); }
    private string _summary = "";
    public string Summary { get => _summary; private set => SetProperty(ref _summary, value); }

    public ImportPlan(Library library, IEnumerable<string> files)
    {
        _library = library;
        var seen = library.Games.Select(g => g.GameId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Items = files.Select(f => new ImportItem(f, library.Target, seen)).ToList();
        foreach (var item in Items)
            item.PropertyChanged += (_, e) => { if (e.PropertyName != nameof(ImportItem.Action)) Recalculate(); };
        Recalculate();
    }

    public void Recalculate()
    {
        var ids = _library.Games.Select(g => g.GameId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var target = _library.Target;
        long bytes = 0;
        int count = 0;
        bool valid = true;
        foreach (var row in Items)
        {
            row.Split = !row.Zso && target.Split(row.Length, (CopyMode)Mode);
            string? error = row.Unreadable ? L("Imagem ilegível", "Unreadable image")
                : !GameFiles.ValidId(row.Id) ? L("Revise o ID", "Check ID")
                : ids.Contains(row.Id) ? L("ID repetido", "Duplicate ID")
                : !GameFiles.ValidTitle(row.Title, row.Split) ? row.Split ? "ASCII · 1–32" : L("Revise o título", "Check title")
                : row.Length == 0 || row.Length > 255 * IsoSplitterService.ChunkSize ? L("Tamanho inválido", "Invalid size")
                : row.Zso && (Mode == (int)CopyMode.Split || (target.Fat || Mode == (int)CopyMode.Fat32) && row.Length > StorageTarget.FatLimit)
                    ? L("Converta para ISO", "Convert to ISO") : null;
            row.Valid = error == null;
            row.Action = error ?? (!row.Identified && !row.Include ? L("Confira a imagem", "Check image")
                : row.Split ? $"UL × {IsoSplitterService.GetChunkCount(row.Length)}" : $"{row.Entry().Media} / {row.Entry().Format}");
            if (!row.Include) continue;
            valid &= row.Valid;
            ids.Add(row.Id);
            count++;
            bytes += row.Length;
        }
        Ready = valid && count > 0 && bytes <= target.Free && _library.CanEdit;
        Summary = $"{count} / {Items.Count}    ·    {Size(bytes)}    ·    {Size(target.Free)} {L("livres", "free")}" +
            (bytes > target.Free ? L("   Espaço insuficiente", "   Insufficient space") : "");
    }
}
