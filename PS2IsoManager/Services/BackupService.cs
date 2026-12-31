using System.IO.Compression;

namespace PS2IsoManager.Services;

public static class BackupService
{
    public static void Create(string root, string destination, CancellationToken ct)
    {
        using var batch = new FileBatch();
        var temp = batch.TempFor(destination);
        var paths = new[] { "ul.cfg", "ul.cfg.bak" }.Select(n => GameFiles.Child(root, n)).Where(File.Exists).ToList();
        foreach (var name in new[] { "CFG", "VMC" })
        {
            var dir = GameFiles.Child(root, name);
            if (Directory.Exists(dir))
                paths.AddRange(Directory.EnumerateFiles(dir).Where(p => p != temp && new FileInfo(p).LinkTarget == null));
        }
        if (paths.Count == 0) throw new IOException(Language.L("Nenhum arquivo de backup encontrado.", "Nothing to back up."));
        using (var output = File.OpenWrite(temp))
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create))
        {
            foreach (var path in paths)
            {
                ct.ThrowIfCancellationRequested();
                zip.CreateEntryFromFile(path, Path.GetRelativePath(root, path).Replace('\\', '/'), CompressionLevel.Fastest);
            }
        }
        ct.ThrowIfCancellationRequested();
        batch.Move(temp, destination);
        batch.Commit();
    }
}
