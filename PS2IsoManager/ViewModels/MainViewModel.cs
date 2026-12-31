using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using PS2IsoManager.Models;
using PS2IsoManager.Services;
using PS2IsoManager.Views;
using static PS2IsoManager.Services.Language;

namespace PS2IsoManager.ViewModels;

public sealed class MainViewModel : ViewModelBase, IDisposable
{
    private Library? _library;
    private GameEntryViewModel? _selected;
    private Bitmap? _cover;
    private string _status = L("Selecione uma pasta para começar.", "Select a folder to get started.");
    private bool _busy, _tiles;
    private int _filter, _sort;
    private string _query = "";
    private readonly List<RelayCommand> _commands = [];
    private readonly HashSet<string> _favorites = Read("favorites").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    private List<GameEntryViewModel> _all = [];
    public List<GameEntryViewModel> Games { get; private set; } = [];
    public bool IsBusy { get => _busy; private set { SetProperty(ref _busy, value); NotifyCommands(); } }
    public bool Tiles { get => _tiles; set => SetProperty(ref _tiles, value); }
    public bool HasUsbPath => _library != null;
    public bool HasSelectedGame => SelectedGame != null;
    public bool HasGames => Games.Count != 0;
    public bool HasIssues => _library?.Problems.Count > 0;
    public string UsbPath => _library?.Target.Root ?? "";
    public string StatusText { get => _status; set => SetProperty(ref _status, value); }
    public Bitmap? LargeCover => _cover;
    public string Query { get => _query; set { if (SetProperty(ref _query, value ?? "")) ApplyFilters(); } }
    public int FilterIndex { get => _filter; set { if (SetProperty(ref _filter, value)) ApplyFilters(); } }
    public int SortIndex { get => _sort; set { if (SetProperty(ref _sort, value)) ApplyFilters(); } }
    public string[] Filters => [L("Todos", "All"), "DVD", "CD", "ISO", "USBExtreme", "ZSO", L("Sem capa", "No cover"),
        L("Com alertas", "With issues"), L("Favoritos", "Favorites")];
    public string[] Sorts => [L("Título", "Title"), L("Tamanho", "Size"), L("Região", "Region"), L("Formato", "Format")];
    public string LibrarySummary => $"{Games.Count} / {_all.Count} {GamesLabel(_all.Count)}    ·    {Size(Games.Sum(g => g.Model.Size))}";
    public string DeviceName => _library?.Target is { } t ? $"{Path.GetFileName(t.Root)}   ·   {t.Format}" : "";
    public string DeviceSpace => _library?.Target is { } t ? $"{Size(t.Free)} {L("livres de", "free of")} {Size(t.Total)}" : "";
    public double UsedPercent => _library?.Target is { Total: > 0 } t ? 100d * (t.Total - t.Free) / t.Total : 0;
    public string DeviceState => _library is not { } lib ? "" : !lib.CanEdit ? L("Somente leitura", "Read only")
        : lib.Problems.Count > 0 ? $"{lib.Problems.Count} {IssuesLabel(lib.Problems.Count)}" : L("Biblioteca aberta", "Library open");
    public string EmptyTitle => !HasUsbPath ? L("Abra sua biblioteca do PS2", "Open your PS2 library")
        : _all.Count == 0 ? L("Biblioteca vazia", "Empty library") : L("Nenhum resultado", "No matches");
    public string EmptyHint => !HasUsbPath
        ? L("Escolha a raiz do pendrive, cartão SD ou uma pasta local.", "Choose the root of a USB drive, SD card or local folder.")
        : _all.Count == 0 ? L("Arraste imagens ISO ou ZSO para esta janela.", "Drop ISO or ZSO images here.")
        : L("Experimente outro termo ou filtro.", "Try a different search or filter.");

    public GameEntryViewModel? SelectedGame
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value)) return;
            var previous = _cover;
            _cover = value?.LoadCover(430);
            OnPropertyChanged(nameof(LargeCover));
            previous?.Dispose();
            OnPropertyChanged(nameof(HasSelectedGame));
            NotifyCommands();
        }
    }

    public RelayCommand SelectFolderCommand { get; }
    public RelayCommand AddGameCommand { get; }
    public RelayCommand DeleteGameCommand { get; }
    public RelayCommand RenameGameCommand { get; }
    public RelayCommand DownloadArtCommand { get; }
    public RelayCommand DownloadAllArtCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand VerifyCommand { get; }
    public RelayCommand ExportCommand { get; }
    public RelayCommand CsvCommand { get; }
    public RelayCommand FavoriteCommand { get; }
    public RelayCommand ConfigCommand { get; }
    public RelayCommand ArtCommand { get; }
    public RelayCommand LookupCommand { get; }
    public RelayCommand CompareCommand { get; }
    public RelayCommand BackupCommand { get; }
    public RelayCommand SyncCommand { get; }

    private static Window Owner => ((IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!).MainWindow!;
    private static IStorageProvider Storage => Owner.StorageProvider;
    private Library Current => _library ?? throw new InvalidOperationException();
    private GameEntry Game => SelectedGame!.Model;
    private bool Editable => _library?.CanEdit == true;

    public MainViewModel()
    {
        SelectFolderCommand = Command(ChooseFolder);
        AddGameCommand = Command(PickGames, () => Editable);
        DeleteGameCommand = Command(Delete, () => Editable && HasSelectedGame);
        RenameGameCommand = Command(() => Rename(false), () => Editable && HasSelectedGame);
        LookupCommand = Command(() => Rename(true), () => Editable && HasSelectedGame);
        DownloadArtCommand = Command(() => Download([Game]), () => Editable && HasSelectedGame && Game.Cover == null);
        DownloadAllArtCommand = Command(() => Download(_all.Select(g => g.Model).Where(g => g.Cover == null).ToList()),
            () => Editable && _all.Any(g => g.CoverPath == null));
        RefreshCommand = Command(() => Open(UsbPath), () => HasUsbPath);
        VerifyCommand = Command(() => Open(UsbPath, true), () => HasUsbPath);
        ExportCommand = Command(Export, () => HasSelectedGame);
        CsvCommand = Command(Csv, () => HasGames);
        FavoriteCommand = Command(Favorite, () => HasSelectedGame);
        ConfigCommand = Command(EditConfig, () => Editable && HasSelectedGame);
        ArtCommand = new RelayCommand(p => _ = Run(() => ImportArt((string)p!)), _ => !IsBusy && Editable && HasSelectedGame);
        _commands.Add(ArtCommand);
        CompareCommand = Command(Compare, () => HasSelectedGame);
        BackupCommand = Command(Backup, () => HasUsbPath);
        SyncCommand = Command(Sync, () => HasGames);
    }

    private RelayCommand Command(Func<Task> execute, Func<bool>? enabled = null)
    {
        var cmd = new RelayCommand(() => _ = Run(execute), () => !IsBusy && (enabled?.Invoke() ?? true));
        _commands.Add(cmd);
        return cmd;
    }

    private void NotifyCommands()
    {
        foreach (var cmd in _commands) cmd.RaiseCanExecuteChanged();
    }

    private async Task Run(Func<Task> action)
    {
        if (IsBusy) return;
        IsBusy = true;
        try { await action(); }
        catch (OperationCanceledException) { StatusText = L("Operação cancelada.", "Operation cancelled."); }
        catch (Exception ex)
        {
            StatusText = ex.Message;
            Save("last-error", $"{DateTimeOffset.Now:u}\n{ex}");
            await MessageDialog.ShowAsync(L("Não foi possível concluir", "Could not complete"), ex.Message);
        }
        finally { IsBusy = false; }
    }

    public Task Restore() => Directory.Exists(Read("settings")) ? OpenFolder(Read("settings")) : Task.CompletedTask;
    public Task OpenFolder(string path) => Run(() => Open(path));
    private async Task ChooseFolder()
    {
        var path = await PickFolder();
        if (path != null) await Open(path);
    }

    private static async Task<string?> PickFolder() =>
        (await Storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = L("Escolha uma pasta", "Choose a folder") })).FirstOrDefault()?.TryGetLocalPath();

    private async Task Open(string path, bool deep = false)
    {
        StatusText = L("Lendo a biblioteca…", "Reading library…");
        Library result;
        try { result = await Task.Run(() => LibraryService.Scan(path, deep)); }
        catch
        {
            if (path == UsbPath) { _library = null; Reload(); }
            throw;
        }
        if (path != UsbPath) { Query = ""; FilterIndex = 0; SelectedGame = null; }
        _library = result;
        Save("settings", path);
        Reload();
        StatusText = result.Damaged ? L("ul.cfg inválido. Gravação bloqueada.", "Invalid ul.cfg. Writes disabled.") : UsbPath;
        if (deep || result.Damaged) await MessageDialog.ShowAsync(L("Diagnóstico", "Diagnostics"), result.Report);
        if (deep && result.Damaged && !result.Target.ReadOnly && File.Exists(Path.Combine(path, "ul.cfg.bak")))
        {
            var recovery = UlCfgService.PreviewRecovery(result.Target);
            var titles = string.Join("\n", recovery.Select(g => g.GameId + "   " + g.DisplayName));
            if (await MessageDialog.ConfirmAsync(L("Restaurar ul.cfg.bak?", "Restore ul.cfg.bak?"),
                L("O índice atual será guardado em um arquivo separado.", "The current index will be kept separately.") + "\n\n" + titles))
            {
                UlCfgService.Recover(result.Target, recovery);
                await Open(path);
            }
        }
    }

    private void Reload()
    {
        var before = _all;
        var id = SelectedGame?.GameId;
        var title = SelectedGame?.DisplayName;
        SelectedGame = null;
        _all = _library?.Games.Select(g => new GameEntryViewModel(g, _favorites.Contains(g.GameId))).ToList() ?? [];
        ApplyFilters();
        SelectedGame = Games.FirstOrDefault(g => g.GameId == id && g.DisplayName == title);
        foreach (var game in before) game.Dispose();
        foreach (var prop in new[] { nameof(HasUsbPath), nameof(UsbPath), nameof(DeviceName), nameof(DeviceSpace),
            nameof(UsedPercent), nameof(DeviceState), nameof(HasIssues) }) OnPropertyChanged(prop);
    }

    private void ApplyFilters()
    {
        var visible = _all.Where(g => (g.DisplayName.Contains(Query.Trim(), StringComparison.CurrentCultureIgnoreCase) ||
            g.GameId.Contains(Query.Trim(), StringComparison.OrdinalIgnoreCase)) && FilterIndex switch
            {
                1 => g.Media == MediaType.DVD,
                2 => g.Media == MediaType.CD,
                3 => g.Model.Source == GameSource.Iso,
                4 => !g.IsDirectIso,
                5 => g.Model.Source == GameSource.Zso,
                6 => g.CoverPath == null,
                7 => g.HasIssues,
                8 => g.Favorite,
                _ => true
            });
        var saved = SelectedGame;
        Games = visible.OrderByDescending(g => SortIndex == 1 ? g.Model.Size : 0)
            .ThenBy(g => SortIndex switch { 2 => g.Model.Region, 3 => g.Format, _ => "" })
            .ThenBy(g => g.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        OnPropertyChanged(nameof(Games));
        SelectedGame = saved != null && Games.Contains(saved) ? saved : null;
        foreach (var name in new[] { nameof(LibrarySummary), nameof(HasGames), nameof(EmptyTitle), nameof(EmptyHint) }) OnPropertyChanged(name);
        NotifyCommands();
    }

    private Task Favorite()
    {
        if (!_favorites.Add(Game.GameId)) _favorites.Remove(Game.GameId);
        Save("favorites", string.Join('\n', _favorites));
        Reload();
        return Task.CompletedTask;
    }

    private static readonly FilePickerFileType Images = new("ISO / ZSO") { Patterns = ["*.iso", "*.ISO", "*.zso", "*.ZSO"] };
    private async Task PickGames()
    {
        var files = await Storage.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true, FileTypeFilter = [Images] });
        await Import(files.Select(f => f.TryGetLocalPath()).OfType<string>().ToList(), Current);
    }
    public Task Drop(string[] files) => Editable ? Run(() => Import(files.ToList(), Current)) : Task.CompletedTask;

    private async Task Import(List<string> files, Library destination)
    {
        if (files.Count == 0) return;
        destination.Target.Check();
        StatusText = L("Analisando imagens…", "Reading images…");
        var plan = await Task.Run(() => new ImportPlan(LibraryService.Scan(destination.Target.Root), files));
        if (!await new ImportDialog { DataContext = plan }.ShowDialog<bool>(Owner)) { StatusText = UsbPath; return; }
        plan.Recalculate();
        if (!plan.Ready) return;
        var items = plan.Items.Where(i => i.Include).ToArray();
        long total = items.Sum(i => i.Length);
        destination.Target.Check(total);
        var failures = new List<string>();
        int successes = 0;
        long completed = 0;
        bool cancelled = false;
        var time = Stopwatch.StartNew();
        await WithProgress(async (dialog, ct) =>
        {
            for (int i = 0; i < items.Length && !ct.IsCancellationRequested; i++)
            {
                var row = items[i];
                int number = i + 1;
                long offset = completed;
                var progress = new Progress<double>(p =>
                {
                    var bytes = offset + p * row.Length;
                    double speed = bytes / Math.Max(0.1, time.Elapsed.TotalSeconds);
                    dialog.UpdateProgress(bytes / total);
                    dialog.SetMessage($"{number}/{items.Length}    {row.Title}   {p:P0}\n{Size((long)speed)}/s   ·   ~{(total - bytes) / Math.Max(1, speed):0} s");
                });
                try
                {
                    await Task.Run(() => IsoSplitterService.ImportAsync(row.SourcePath, destination.Target,
                        row.Entry(), plan.Verify, progress, ct));
                    successes++;
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { failures.Add(row.Name + " — " + ex.Message); }
                completed += row.Length;
            }
            cancelled = ct.IsCancellationRequested;
        });
        if (destination.Target.Root == UsbPath) await Open(UsbPath);
        string summary = $"{L("Importações", "Imports")}   {successes}/{items.Length}   ·   {L("Falhas", "Errors")}   {failures.Count}";
        if (cancelled) summary += L("   ·   Fila cancelada", "   ·   Queue cancelled");
        StatusText = summary;
        await MessageDialog.ShowAsync(L("Resultado da fila", "Queue result"), summary + "\n" + string.Join('\n', failures));
    }

    private static async Task WithProgress(Func<ProgressDialog, CancellationToken, Task> work)
    {
        var dialog = new ProgressDialog();
        var shown = dialog.ShowDialog<bool>(Owner);
        try { await work(dialog, dialog.CancellationToken); }
        finally { dialog.CloseDialog(); await shown; }
    }

    private async Task Delete()
    {
        var game = Game;
        var target = Current.Target;
        string question = $"{game.DisplayName}   ·   {game.GameId}   ·   {Size(game.Size)}\n{target.Root}\n\n" +
            L("Os arquivos deste jogo serão excluídos permanentemente.", "This game's files will be permanently deleted.");
        if (!await MessageDialog.ConfirmAsync(L("Excluir jogo?", "Delete game?"), question)) return;
        try { await Task.Run(() => IsoSplitterService.Delete(target, game)); }
        finally { await Open(target.Root); }
    }

    private async Task Rename(bool lookup)
    {
        var game = Game;
        var target = Current.Target;
        string? title = lookup ? await GameNameLookupService.LookupAsync(game.GameId) : game.DisplayName;
        if (title == null) { StatusText = L("Título não encontrado.", "Title unavailable."); return; }
        title = await MessageDialog.PromptAsync(L("Renomear", "Rename"), game.Direct ? game.GameId :
            L("USBExtreme aceita até 32 caracteres ASCII.", "USBExtreme accepts up to 32 ASCII characters."), GameFiles.Suggest(title, !game.Direct));
        if (string.IsNullOrWhiteSpace(title) || title == game.DisplayName) return;
        try { await Task.Run(() => IsoSplitterService.Rename(target, game, title)); }
        finally { await Open(target.Root); }
        SelectedGame = Games.FirstOrDefault(g => g.GameId == game.GameId && g.DisplayName == title);
    }

    private async Task Download(List<GameEntry> games)
    {
        var target = Current.Target;
        int ok = 0, attempted = 0;
        await WithProgress(async (dlg, ct) =>
        {
            foreach (var game in games)
            {
                if (ct.IsCancellationRequested) break;
                dlg.SetMessage($"{++attempted}/{games.Count}    {game.DisplayName}");
                target.Check();
                try
                {
                    if (await CoverArtService.DownloadCoverAsync(game.GameId, target.Root, ct: ct) != null) ok++;
                }
                catch (OperationCanceledException) { break; }
                dlg.UpdateProgress((double)attempted / games.Count);
            }
        });
        await Open(target.Root);
        StatusText = $"{L("Capas obtidas", "Covers downloaded")}   {ok}/{games.Count}";
    }

    private async Task EditConfig()
    {
        var target = Current.Target;
        var config = GameConfig.Load(target, Game.GameId);
        var value = await new ConfigDialog(config).ShowDialog<string?>(Owner);
        if (value != null) config.Write(target, value);
    }

    private async Task ImportArt(string suffix)
    {
        var game = Game;
        var target = Current.Target;
        var file = (await Storage.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [FilePickerFileTypes.ImageAll] })).FirstOrDefault()?.TryGetLocalPath();
        if (file == null) return;
        using (var lease = target.Acquire())
        {
            var dir = Directory.CreateDirectory(GameFiles.Child(target.Root, "ART")).FullName;
            string dest = GameFiles.Child(dir, $"{game.GameId}_{suffix}.png");
            if (Directory.EnumerateFiles(dir).Any(p => string.Equals(Path.GetFileNameWithoutExtension(p),
                game.GameId + "_" + suffix, StringComparison.OrdinalIgnoreCase)))
                throw new IOException(L("Já existe uma arte. A original foi preservada.", "Artwork already exists. Original preserved."));
            using var stream = File.OpenRead(file);
            int width = suffix switch { "BG" => 640, "LGO" => 300, "SCR" or "SCR2" => 250, _ => 140 };
            using var cover = Bitmap.DecodeToWidth(stream, width);
            using var batch = new FileBatch();
            var tmp = batch.TempFor(dest);
            using (var output = File.OpenWrite(tmp)) cover.Save(output);
            batch.Move(tmp, dest);
            batch.Commit();
        }
        await Open(target.Root);
    }

    private async Task Export()
    {
        var game = Game;
        bool encode = game.Source == GameSource.Iso;
        string ext = encode ? ".zso" : ".iso";
        var path = (await Storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = game.GameId + "." + GameFiles.Suggest(game.DisplayName, false) + ext,
            DefaultExtension = ext[1..]
        }))?.TryGetLocalPath();
        if (path == null) return;
        var sources = GameFiles.Paths(UsbPath, game);
        await WithProgress(async (dlg, ct) =>
        {
            dlg.SetMessage(Path.GetFileName(path));
            var p = new Progress<double>(dlg.UpdateProgress);
            await Task.Run(() => DiscImage.Export(sources, path, encode, game.Source == GameSource.Zso, p, ct));
        });
        StatusText = path;
    }

    private async Task Compare()
    {
        var sources = GameFiles.Paths(UsbPath, Game);
        var path = (await Storage.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [Images] })).FirstOrDefault()?.TryGetLocalPath();
        if (path == null) return;
        await WithProgress(async (dlg, ct) =>
        {
            dlg.SetMessage(L("Comparando os arquivos…", "Comparing files…"));
            using var file = File.OpenRead(path);
            await Task.Run(() => IsoSplitterService.CompareAsync(file, sources, dlg.UpdateProgress, ct));
        });
        await MessageDialog.ShowAsync(L("Verificação", "Verification"), L("Os arquivos são idênticos.", "Files are identical."));
    }

    private async Task Csv()
    {
        var path = (await Storage.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = "PS2.csv", DefaultExtension = "csv" }))?.TryGetLocalPath();
        if (path == null) return;
        LibraryService.ExportCsv(path, Games.Select(g => g.Model));
        StatusText = path;
    }

    private async Task Sync()
    {
        var folder = await PickFolder();
        if (folder == null || folder == UsbPath) return;
        var destination = await Task.Run(() => LibraryService.Scan(folder));
        if (!destination.CanEdit) throw new IOException(L("Destino somente leitura.", "Read-only destination."));
        var files = Games.Where(g => g.IsDirectIso).Select(g => GameFiles.Paths(UsbPath, g.Model).Single()).ToList();
        if (files.Count == 0) { StatusText = L("Exporte as partes como ISO primeiro.", "Export the parts to ISO first."); return; }
        await Import(files, destination);
    }

    private async Task Backup()
    {
        var folder = await PickFolder();
        if (folder == null) return;
        string root = UsbPath;
        string output = Path.Combine(folder, $"OPL-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        await WithProgress(async (dlg, ct) =>
        {
            dlg.SetMessage("ul.cfg  /  CFG  /  VMC");
            await Task.Run(() => BackupService.Create(root, output, ct));
        });
        StatusText = output;
    }

    public void Dispose()
    {
        _cover?.Dispose();
        foreach (var game in _all) game.Dispose();
    }
}
