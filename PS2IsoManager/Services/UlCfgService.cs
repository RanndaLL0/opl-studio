using System.Text;
using PS2IsoManager.Models;
using static PS2IsoManager.Services.Language;

namespace PS2IsoManager.Services;

public sealed record Catalogue(List<GameEntry> Games, List<string> Errors);

public static class UlCfgService
{
    private const int RecordSize = 64;
    private static byte[] ReadBytes(string path)
    {
        GameFiles.RejectLink(path);
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length > 16 * 1024 * 1024) throw new InvalidDataException("ul.cfg > 16 MiB");
            byte[] data = new byte[file.Length];
            file.ReadExactly(data);
            return data;
        }
        catch (FileNotFoundException) { return []; }
    }

    public static Catalogue Inspect(string path) => Parse(ReadBytes(path));

    private static Catalogue Parse(byte[] data)
    {
        var result = new Catalogue([], []);
        if (data.Length % RecordSize != 0)
            result.Errors.Add(L("ul.cfg incompleto. Restaure um backup.", "Truncated ul.cfg. Restore a backup."));
        for (int offset = 0; offset <= data.Length - RecordSize; offset += RecordSize)
        {
            var record = data.AsSpan(offset, RecordSize);
            var title = Encoding.ASCII.GetString(record[..32]).TrimEnd('\0');
            var startup = Encoding.ASCII.GetString(record.Slice(32, 15)).TrimEnd('\0');
            var media = (MediaType)record[0x30];
            if (!startup.StartsWith("ul.", StringComparison.Ordinal) || !GameFiles.ValidId(startup[3..]) ||
                string.IsNullOrWhiteSpace(title) || title.Any(char.IsControl) || record[..32].ContainsAnyInRange((byte)128, byte.MaxValue) ||
                record[0x2F] == 0 || media is not (MediaType.CD or MediaType.DVD))
            {
                result.Errors.Add(L("Registro inválido em ul.cfg", "Invalid ul.cfg record") + $" #{offset / RecordSize + 1}");
                continue;
            }
            result.Games.Add(new GameEntry { DisplayName = title, GameId = startup[3..], ChunkCount = record[0x2F], Media = media });
        }
        return result;
    }

    public static List<GameEntry> ReadAll(string path) => RequireValid(Inspect(path));
    private static List<GameEntry> RequireValid(Catalogue catalog)
    {
        if (catalog.Errors.Count != 0) throw new InvalidDataException(string.Join("\n", catalog.Errors));
        return catalog.Games;
    }

    private static byte[] Record(GameEntry game)
    {
        GameFiles.Validate(game.DisplayName, game.GameId, true);
        if (game.Direct || game.ChunkCount == 0 || game.Media is not (MediaType.CD or MediaType.DVD))
            throw new InvalidDataException("ul.cfg");
        var data = new byte[RecordSize];
        Encoding.ASCII.GetBytes(game.DisplayName, data);
        Encoding.ASCII.GetBytes("ul." + game.GameId, data.AsSpan(32));
        data[0x2F] = game.ChunkCount;
        data[0x30] = (byte)game.Media;
        data[0x35] = 8;
        return data;
    }

    private static void Update(string path, Func<byte[], List<GameEntry>, byte[]> change)
    {
        byte[] before = ReadBytes(path);
        byte[] after = change(before, RequireValid(Parse(before)));
        RequireValid(Parse(after));
        using var batch = new FileBatch();
        string Stage(byte[] bytes)
        {
            string temp = batch.TempFor(path);
            using var output = File.OpenWrite(temp);
            output.Write(bytes);
            output.Flush(true);
            return temp;
        }
        string next = Stage(after);
        if (File.Exists(path))
        {
            GameFiles.RejectLink(path + ".bak");
            File.Move(Stage(before), path + ".bak", true);
        }
        if (!ReadBytes(path).AsSpan().SequenceEqual(before))
            throw new IOException(L("ul.cfg mudou. Atualize a lista.", "ul.cfg changed. Refresh first."));
        File.Move(next, path, true);
        batch.Commit();
    }

    public static List<GameEntry> PreviewRecovery(StorageTarget target)
    {
        var backup = GameFiles.Child(target.Root, "ul.cfg.bak");
        var games = ReadAll(backup);
        if (games.Count == 0 || games.SelectMany(g => GameFiles.Paths(target.Root, g)).Any(p => !File.Exists(p)))
            throw new InvalidDataException(L("O backup está vazio ou faltam partes.", "Empty backup or missing parts."));
        return games;
    }

    public static void Recover(StorageTarget target, List<GameEntry> expected)
    {
        using var lease = target.Acquire();
        var path = GameFiles.Child(target.Root, "ul.cfg");
        var damaged = ReadBytes(path);
        var backup = ReadBytes(path + ".bak");
        var preview = PreviewRecovery(target);
        if (Parse(damaged).Errors.Count == 0 || !preview.SelectMany(Record).SequenceEqual(expected.SelectMany(Record))
            || !ReadBytes(path + ".bak").SequenceEqual(backup))
            throw new IOException(L("O catálogo mudou.", "The catalogue changed."));
        using var batch = new FileBatch();
        string next = batch.TempFor(path);
        using (var output = File.OpenWrite(next)) { output.Write(backup); output.Flush(true); }
        File.Copy(path, path + ".damaged-" + Guid.NewGuid().ToString("N"));
        File.Move(next, path, true);
        batch.Commit();
    }

    public static void WriteAll(string path, List<GameEntry> entries) =>
        Update(path, (_, _) => entries.SelectMany(Record).ToArray());

    public static void AppendEntry(string path, GameEntry game) => Update(path, (bytes, list) =>
    {
        if (list.Any(g => g.GameId == game.GameId)) throw new IOException(L("ID duplicado", "Duplicate ID"));
        return [..bytes, ..Record(game)];
    });

    private static int Find(List<GameEntry> games, string id, GameEntry? expected)
    {
        var matches = games.Select((g, i) => (g, i)).Where(pair => pair.g.GameId == id &&
            (expected == null || pair.g.DisplayName == expected.DisplayName && pair.g.Media == expected.Media &&
            pair.g.ChunkCount == expected.ChunkCount)).ToArray();
        if (matches.Length != 1) throw new InvalidDataException(L("Registro ambíguo ou ausente.", "Ambiguous or missing record."));
        return matches[0].i * RecordSize;
    }

    public static void DeleteEntry(string path, string id, GameEntry? expected = null) => Update(path, (bytes, list) =>
    {
        int offset = Find(list, id, expected);
        return [..bytes.AsSpan(0, offset), ..bytes.AsSpan(offset + RecordSize)];
    });

    public static void RenameEntry(string path, string id, string title, GameEntry? expected = null) => Update(path, (bytes, list) =>
    {
        GameFiles.Validate(title, id, true);
        int offset = Find(list, id, expected);
        var next = bytes.ToArray();
        var field = next.AsSpan(offset, 32);
        field.Clear();
        Encoding.ASCII.GetBytes(title, field);
        return next;
    });
}
