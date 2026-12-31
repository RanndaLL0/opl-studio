using PS2IsoManager.Models;
using static PS2IsoManager.Services.Language;

namespace PS2IsoManager.Services;

public static class IsoSplitterService
{
    public const long ChunkSize = 1L << 30;
    private const int BufferSize = 1024 * 1024;

    public static byte GetChunkCount(long size) => size is > 0 and <= 255 * ChunkSize
        ? (byte)((size - 1) / ChunkSize + 1) : throw new InvalidDataException(L("Tamanho inválido.", "Invalid size."));

    public static async Task<byte> SplitAsync(string isoPath, string outputDir, string gameName, string gameId,
        IProgress<double>? progress = null, CancellationToken ct = default, IProgress<string>? statusProgress = null)
    {
        var entry = new GameEntry { DisplayName = gameName, GameId = gameId, Media = MediaType.DVD };
        await ImportAsync(isoPath, StorageTarget.Inspect(outputDir), entry, false, progress, ct, false);
        return entry.ChunkCount;
    }

    public static async Task<string> CopyIsoAsync(string isoPath, string usbRoot, string displayName, string gameId,
        MediaType mediaType, IProgress<double>? progress = null, CancellationToken ct = default, IProgress<string>? statusProgress = null)
    {
        var entry = new GameEntry { DisplayName = displayName, GameId = gameId, Media = mediaType, Source = GameSource.Iso };
        await ImportAsync(isoPath, StorageTarget.Inspect(usbRoot), entry, false, progress, ct);
        return entry.IsoFileName!;
    }

    public static async Task ImportAsync(string inputPath, StorageTarget target, GameEntry game, bool verify,
        IProgress<double>? progress, CancellationToken ct, bool register = true)
    {
        ct.ThrowIfCancellationRequested();
        GameFiles.Validate(game.DisplayName, game.GameId, !game.Direct);
        using var input = File.OpenRead(inputPath);
        long length = input.Length;
        if (length == 0 || game.Size > 0 && length != game.Size || game.Direct && target.Fat && length > StorageTarget.FatLimit)
            throw new InvalidDataException(L("Tamanho incompatível ou origem alterada.", "Unsupported size or source changed."));
        using var lease = target.Acquire();
        target.Check(length);
        var cfg = GameFiles.Child(target.Root, "ul.cfg");
        if (UlCfgService.ReadAll(cfg).Any(g => g.GameId == game.GameId) || HasDirectGame(target.Root, game.GameId))
            throw new IOException(L("ID duplicado.", "Duplicate ID."));
        game.ChunkCount = game.Direct ? (byte)1 : GetChunkCount(length);
        if (game.Direct)
        {
            var dir = GameFiles.Child(target.Root, game.Media.ToString());
            Directory.CreateDirectory(dir);
            game.IsoFileName = $"{game.GameId}.{game.DisplayName}.{game.Format.ToLowerInvariant()}";
        }
        var paths = GameFiles.Paths(target.Root, game);
        foreach (string path in paths) GameFiles.RequireFree(path);
        using var batch = new FileBatch();
        var staged = paths.Select(batch.TempFor).ToArray();
        var buffer = new byte[BufferSize];
        long done = 0;
        foreach (var temp in staged)
        {
            ct.ThrowIfCancellationRequested();
            using var output = File.OpenWrite(temp);
            long remaining = game.Direct ? length : Math.Min(ChunkSize, length - done);
            while (remaining > 0)
            {
                int count = (int)Math.Min(buffer.Length, remaining);
                await input.ReadExactlyAsync(buffer.AsMemory(0, count), ct);
                await output.WriteAsync(buffer.AsMemory(0, count), ct);
                remaining -= count;
                done += count;
                progress?.Report((double)done / length * (verify ? 0.5 : 1));
            }
            output.Flush(true);
        }
        if (input.Length != length || done != length) throw new EndOfStreamException();
        if (verify)
        {
            input.Position = 0;
            await CompareAsync(input, staged, p => progress?.Report(0.5 + 0.5 * p), ct);
        }
        ct.ThrowIfCancellationRequested();
        target.Check();
        for (int i = 0; i < paths.Length; i++) batch.Move(staged[i], paths[i]);
        if (!game.Direct && register) UlCfgService.AppendEntry(cfg, game);
        batch.Commit();
    }

    private static bool HasDirectGame(string root, string id)
    {
        foreach (var media in new[] { "CD", "DVD" })
        {
            var dir = GameFiles.Child(root, media);
            if (!Directory.Exists(dir)) continue;
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                if (Path.GetExtension(file).ToLowerInvariant() is not (".iso" or ".zso")) continue;
                if (new FileInfo(file).LinkTarget != null) continue;
                if ((LibraryService.ParseName(file).Id ?? Iso9660Reader.ExtractGameId(file)) == id) return true;
            }
        }
        return false;
    }

    public static async Task CompareAsync(Stream original, string[] paths, Action<double>? progress, CancellationToken ct)
    {
        var buffer = new byte[BufferSize];
        var copy = new byte[BufferSize];
        foreach (var path in paths)
        {
            using var part = File.OpenRead(path);
            while (part.Position < part.Length)
            {
                int n = (int)Math.Min(buffer.Length, part.Length - part.Position);
                await part.ReadExactlyAsync(copy.AsMemory(0, n), ct);
                await original.ReadExactlyAsync(buffer.AsMemory(0, n), ct);
                if (!buffer.AsSpan(0, n).SequenceEqual(copy.AsSpan(0, n)))
                    throw new InvalidDataException(L("Conteúdo diferente", "Content mismatch") + " — " + path);
                progress?.Invoke((double)original.Position / original.Length);
            }
        }
        if (original.Position != original.Length) throw new EndOfStreamException();
    }

    public static void Rename(StorageTarget target, GameEntry game, string title)
    {
        using var lease = target.Acquire();
        GameFiles.Validate(title, game.GameId, !game.Direct);
        var cfg = GameFiles.Child(target.Root, "ul.cfg");
        var entries = UlCfgService.ReadAll(cfg);
        if (!game.Direct && entries.Count(e => e.GameId == game.GameId &&
            OplCrc32.Compute(e.DisplayName) == OplCrc32.Compute(game.DisplayName)) != 1)
            throw new InvalidDataException(L("Partes compartilhadas ou ausentes.", "Shared or missing parts."));
        var from = GameFiles.Paths(target.Root, game);
        ValidateSelection(game, from);
        var to = game.Direct
            ? [GameFiles.Child(Path.GetDirectoryName(from[0])!, $"{game.GameId}.{title}.{game.Format.ToLowerInvariant()}")]
            : GameFiles.Parts(target.Root, title, game.GameId, game.ChunkCount);
        using var batch = new FileBatch();
        MoveAll(batch, from, to);
        if (!game.Direct) UlCfgService.RenameEntry(cfg, game.GameId, title, game);
        batch.Commit();
    }

    public static void RenameChunks(string outputDir, string oldName, string newName, string gameId, byte chunkCount)
    {
        GameFiles.Validate(newName, gameId, true);
        using var batch = new FileBatch();
        MoveAll(batch, GameFiles.Parts(outputDir, oldName, gameId, chunkCount),
            GameFiles.Parts(outputDir, newName, gameId, chunkCount));
        batch.Commit();
    }

    private static void ValidateSelection(GameEntry game, string[] paths)
    {
        if (game.Size != 0 && paths.Sum(p => new FileInfo(p).Length) != game.Size)
            throw new IOException(L("Os arquivos mudaram. Atualize a lista.", "Files changed. Refresh the list."));
    }

    private static void MoveAll(FileBatch batch, string[] from, string[] to)
    {
        for (int i = 0; i < from.Length; i++)
        {
            if (!File.Exists(from[i])) throw new FileNotFoundException(from[i]);
            if (from[i] != to[i]) GameFiles.RequireFree(to[i]);
        }
        for (int i = 0; i < from.Length; i++) batch.Move(from[i], to[i]);
    }

    public static void Delete(StorageTarget target, GameEntry game)
    {
        using var lease = target.Acquire();
        var cfg = GameFiles.Child(target.Root, "ul.cfg");
        var entries = UlCfgService.ReadAll(cfg);
        if (!game.Direct && entries.Count(e => e.GameId == game.GameId &&
            OplCrc32.Compute(e.DisplayName) == OplCrc32.Compute(game.DisplayName)) != 1)
            throw new InvalidDataException(L("Partes compartilhadas ou ausentes.", "Shared or missing parts."));
        var paths = GameFiles.Paths(target.Root, game);
        ValidateSelection(game, paths);
        string token = Guid.NewGuid().ToString("N");
        var trash = paths.Select(p => p + ".ps2-delete-" + token).ToArray();
        using var batch = new FileBatch();
        MoveAll(batch, paths, trash);
        if (!game.Direct) UlCfgService.DeleteEntry(cfg, game.GameId, game);
        batch.Commit();
        foreach (var path in trash) File.Delete(path);
    }
}
