using PS2IsoManager.Models;
using System.Text.RegularExpressions;
using static PS2IsoManager.Services.Language;

namespace PS2IsoManager.Services;

public sealed record Library(StorageTarget Target, List<GameEntry> Games, List<string> Problems, bool Damaged)
{
    public bool CanEdit => !Damaged && !Target.ReadOnly;
    public string Report => string.Join('\n', new[]
    {
        $"{Games.Count} {GamesLabel(Games.Count)}  ·  {Size(Games.Sum(g => g.Size))}",
        $"{Problems.Count} {IssuesLabel(Problems.Count)}  ·  {Games.Count(g => g.Cover == null)} {L("sem capa", "without cover")}",
        string.Join("\n", Problems.Select(p => "• " + p)),
        L("\nVerificação estrutural. Nenhum arquivo foi alterado.", "\nStructural check. No files were changed.")
    }.Where(s => s.Length > 0));
}

public static class LibraryService
{
    private static readonly Regex FileName = new(@"^([A-Z]{4}[_-][0-9]{3}\.[0-9]{2})\.(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static (string? Id, string Title) ParseName(string path)
    {
        string title = Path.GetFileNameWithoutExtension(path);
        var match = FileName.Match(title);
        return match.Success ? (match.Groups[1].Value.ToUpperInvariant(), match.Groups[2].Value) : (null, title);
    }

    public static Library Scan(string root, bool deep = false)
    {
        var target = StorageTarget.Inspect(root);
        var catalog = UlCfgService.Inspect(GameFiles.Child(root, "ul.cfg"));
        var problems = new List<string>(catalog.Errors);
        var games = catalog.Games;
        var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in games)
        {
            var parts = GameFiles.Parts(root, game.DisplayName, game.GameId, game.ChunkCount);
            for (int i = 0; i < parts.Length; i++)
            {
                string name = Path.GetFileName(parts[i]);
                if (!expected.Add(name)) game.Issues.Add(L("Parte compartilhada", "Shared part") + " " + name);
                var file = new FileInfo(parts[i]);
                if (!file.Exists)
                {
                    game.Issues.Add(L("Parte ausente", "Missing part") + " " + name);
                    continue;
                }
                game.Size += file.Length;
                if (file.Length == 0 || file.Length > IsoSplitterService.ChunkSize ||
                    i < parts.Length - 1 && file.Length != IsoSplitterService.ChunkSize)
                    game.Issues.Add(L("Tamanho inesperado", "Unexpected size") + " " + name);
            }
        }
        foreach (var path in Directory.EnumerateFiles(root))
        {
            string name = Path.GetFileName(path);
            if (Regex.IsMatch(name, @"^ul\.[a-fA-F0-9]{8}\..+\.[0-9a-fA-F]{2}$") && !expected.Contains(name))
                problems.Add(L("Parte sem registro", "Unregistered part") + " — " + name);
            if (name.StartsWith(".ps2-") || name.Contains(".ps2-delete-"))
                problems.Add(L("Operação pendente", "Pending operation") + " — " + name);
        }
        foreach (var media in new[] { MediaType.DVD, MediaType.CD })
        {
            var folder = GameFiles.Child(root, media.ToString());
            if (!Directory.Exists(folder)) continue;
            foreach (var path in Directory.EnumerateFiles(folder))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (Path.GetFileName(path).StartsWith(".ps2-") || path.Contains(".ps2-delete-"))
                    problems.Add(L("Operação pendente", "Pending operation") + " — " + Path.GetFileName(path));
                if (ext is not (".iso" or ".zso")) continue;
                var file = new FileInfo(path);
                if (file.LinkTarget != null) { problems.Add(L("Link ignorado", "Link skipped") + " — " + file.Name); continue; }
                var (id, title) = ParseName(path);
                string? internalId = id == null || deep ? Iso9660Reader.ExtractGameId(path) : null;
                if ((id ?? internalId) is not { } gameId)
                {
                    problems.Add(L("ID desconhecido", "Unknown ID") + " — " + file.Name);
                    continue;
                }
                var game = new GameEntry
                {
                    GameId = gameId,
                    DisplayName = title,
                    Media = media,
                    ChunkCount = 1,
                    IsoFileName = file.Name,
                    Size = file.Length,
                    Source = ext == ".iso" ? GameSource.Iso : GameSource.Zso
                };
                if (file.Length == 0) game.Issues.Add(L("Arquivo vazio", "Empty file"));
                if (deep && internalId == null) game.Issues.Add(L("Confira SYSTEM.CNF e a imagem.", "Check SYSTEM.CNF and the image."));
                if (deep && internalId != null && gameId != internalId) game.Issues.Add(L("ID interno diferente", "Different internal ID") + " " + internalId);
                if (media == MediaType.CD && file.Length > 800L * 1024 * 1024)
                    game.Issues.Add(L("Confira se a mídia é DVD.", "Check if this is a DVD."));
                games.Add(game);
            }
        }
        foreach (var group in games.GroupBy(g => g.GameId, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            foreach (var game in group) game.Issues.Add(L("ID repetido", "Duplicate ID") + " " + game.GameId);
        var art = GameFiles.Child(root, "ART");
        var covers = Directory.Exists(art)
            ? Directory.EnumerateFiles(art).Where(p => Path.GetExtension(p).ToLowerInvariant() is ".jpg" or ".png" or ".bmp" or ".jpeg")
                .Where(p => new FileInfo(p).LinkTarget == null)
                .ToLookup(p => Path.GetFileNameWithoutExtension(p), StringComparer.OrdinalIgnoreCase)
            : null;
        foreach (var game in games)
        {
            game.Cover = covers?[game.GameId + "_COV"].FirstOrDefault();
            problems.AddRange(game.Issues.Select(issue => $"{game.DisplayName} ({game.Format}) — {issue}"));
        }
        return new Library(target, games, problems, catalog.Errors.Count > 0);
    }

    public static void ExportCsv(string path, IEnumerable<GameEntry> games)
    {
        static string Field(string s) => "\"" + ("=+-@\t\r".Contains(s.FirstOrDefault()) ? "'" : "") + s.Replace("\"", "\"\"") + "\"";
        using var file = File.Open(path, FileMode.CreateNew, FileAccess.Write);
        using var writer = new StreamWriter(file, System.Text.Encoding.UTF8);
        writer.WriteLine(L("Título,ID,Mídia,Formato,Bytes,Região", "Title,ID,Media,Format,Bytes,Region"));
        foreach (var game in games)
            writer.WriteLine($"{Field(game.DisplayName)},{game.GameId},{game.Media},{game.Format},{game.Size},{game.Region}");
    }
}
