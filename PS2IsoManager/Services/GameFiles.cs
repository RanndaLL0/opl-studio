using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PS2IsoManager.Models;
using static PS2IsoManager.Services.Language;

namespace PS2IsoManager.Services;

public static class GameFiles
{
    public static readonly Regex IdPattern = new(@"\A[A-Z]{4}[_-][0-9]{3}\.[0-9]{2}\z", RegexOptions.CultureInvariant);
    private const string Invalid = "<>:\"/\\|?*";

    public static bool ValidId(string id) => IdPattern.IsMatch(id);
    public static bool ValidTitle(string title, bool split) =>
        !string.IsNullOrWhiteSpace(title) && title == title.Trim() && !title.EndsWith('.') &&
        !title.Any(c => char.IsControl(c) || (split ? c > 126 : Invalid.Contains(c))) &&
        (split ? title.Length <= 32 : Encoding.UTF8.GetByteCount(title) <= 140);

    public static string Suggest(string title, bool split)
    {
        var clean = new StringBuilder();
        foreach (var rune in title.Normalize(NormalizationForm.FormD).EnumerateRunes())
        {
            if (Rune.IsControl(rune) || split && (rune.Value > 126 || Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark))
                continue;
            clean.Append(rune.IsAscii && Invalid.Contains((char)rune.Value) ? "-" : rune.ToString());
            if (split && clean.Length >= 32) break;
        }
        return clean.ToString().Normalize().Trim().TrimEnd('.').TrimEnd();
    }

    public static void Validate(string title, string id, bool split)
    {
        if (!ValidId(id)) throw new InvalidDataException(L("Use um ID como SLUS_202.65.", "Use an ID such as SLUS_202.65."));
        if (!ValidTitle(title, split)) throw new InvalidDataException(split
            ? L("Use até 32 caracteres ASCII sem acentos.", "Use up to 32 ASCII characters.")
            : L("Revise o nome do arquivo.", "Check the file name."));
    }

    public static string Child(string root, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || Path.GetFileName(name) != name ||
            name.IndexOfAny(['/', '\\', '\0']) >= 0 || Path.IsPathRooted(name))
            throw new InvalidDataException(L("Nome de arquivo inválido.", "Invalid file name."));
        var path = Path.Combine(root, name);
        RejectLink(path);
        return path;
    }

    public static void RejectLink(string path)
    {
        if (new FileInfo(path).LinkTarget != null)
            throw new IOException(L("Link simbólico ignorado", "Symbolic link skipped") + " — " + path);
    }

    public static string[] Parts(string root, string title, string id, byte count)
    {
        if (!ValidId(id) || count == 0) throw new InvalidDataException("ul.cfg");
        string crc = OplCrc32.ComputeHex(title);
        return Enumerable.Range(0, count).Select(i => Child(root, $"ul.{crc}.{id}.{i:X2}")).ToArray();
    }

    public static string[] Paths(string root, GameEntry game) => game.Direct
        ? [Child(Child(root, game.Media.ToString()), game.IsoFileName!)]
        : Parts(root, game.DisplayName, game.GameId, game.ChunkCount);

    public static void RequireFree(string path)
    {
        RejectLink(path);
        if (Path.Exists(path)) throw new IOException(L("Já existe", "Already exists") + " — " + path);
    }
}

// Keep an undo list until all parts and the catalogue have been committed.
internal sealed class FileBatch : IDisposable
{
    private readonly List<string> _temps = [];
    private readonly Stack<(string From, string To)> _undo = new();
    private bool _committed;

    public string TempFor(string path)
    {
        var temp = Path.Combine(Path.GetDirectoryName(path)!, $".ps2-{Guid.NewGuid():N}.tmp");
        using var file = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        _temps.Add(temp);
        return temp;
    }

    public void Move(string from, string to)
    {
        if (from == to) return;
        GameFiles.RejectLink(from);
        GameFiles.RequireFree(to);
        File.Move(from, to);
        _undo.Push((to, from));
    }

    public void Commit() => _committed = true;

    public void Dispose()
    {
        List<Exception> failures = [];
        if (!_committed)
        {
            foreach (var (from, to) in _undo)
            {
                try { File.Move(from, to); }
                catch (Exception e) { failures.Add(e); }
            }
        }
        foreach (var temp in _temps)
        {
            try { File.Delete(temp); }
            catch (Exception e) { failures.Add(e); }
        }
        if (failures.Count > 0)
            throw new AggregateException(L("Verifique os arquivos pendentes.", "Check pending files."), failures);
    }
}
