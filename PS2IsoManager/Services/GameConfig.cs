using System.Text;
using static PS2IsoManager.Services.Language;

namespace PS2IsoManager.Services;

public sealed record GameConfig(string Id, string? Original)
{
    private static readonly UTF8Encoding Encoding = new(false, true);

    private static string ConfigPath(StorageTarget target, string id)
    {
        if (!GameFiles.ValidId(id)) throw new InvalidDataException("ID");
        return GameFiles.Child(GameFiles.Child(target.Root, "CFG"), id + ".cfg");
    }

    public static GameConfig Load(StorageTarget target, string id)
    {
        var path = ConfigPath(target, id);
        if (!File.Exists(path)) return new(id, null);
        if (new FileInfo(path).Length > 65536) throw new InvalidDataException("CFG > 64 KiB");
        return new(id, File.ReadAllText(path, Encoding));
    }

    public void Write(StorageTarget target, string value)
    {
        if (value == Original) return;
        if (string.IsNullOrWhiteSpace(value) || Encoding.GetByteCount(value) > 65536 || value.Contains('\0'))
            throw new InvalidDataException("CFG");
        foreach (var line in value.Split('\n').Select(s => s.Trim()))
            if (line.Length > 0 && !line.StartsWith('#') && !line.StartsWith(';') && line.IndexOf('=') <= 0)
                throw new InvalidDataException(L("Use chave=valor em cada linha.", "Use key=value on each line."));
        using var lease = target.Acquire();
        var path = ConfigPath(target, Id);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (Load(target, Id) != this) throw new IOException(L("O CFG mudou. Abra novamente.", "CFG changed. Reopen it."));
        using var batch = new FileBatch();
        var temp = batch.TempFor(path);
        File.WriteAllText(temp, value, Encoding);
        if (Original != null)
        {
            var backup = path + ".bak";
            GameFiles.RejectLink(backup);
            var copy = batch.TempFor(path);
            File.Copy(path, copy, true);
            File.Move(copy, backup, true);
        }
        File.Move(temp, path, Original != null);
        batch.Commit();
    }
}
