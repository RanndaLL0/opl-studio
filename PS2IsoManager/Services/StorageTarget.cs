using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using static PS2IsoManager.Services.Language;

namespace PS2IsoManager.Services;

public enum CopyMode { Auto, Fat32, Direct, Split }

public sealed record StorageTarget(string Root, string Mount, string Format, string Identity, long Free, long Total, bool ReadOnly)
{
    [DllImport("libc", EntryPoint = "access", SetLastError = true)]
    private static extern int Access(string path, int mode);
    public const long FatLimit = uint.MaxValue;
    public bool Fat => Format is "VFAT" or "FAT32" or "FAT" or "MSDOS";
    public bool Known => Fat || Format is "EXFAT" or "CIFS" or "SMB3";
    public bool Split(long size, CopyMode mode) => mode == CopyMode.Split ||
        size > FatLimit && (Fat || mode == CopyMode.Fat32 || mode == CopyMode.Auto && !Known);

    public static StorageTarget Inspect(string root)
    {
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
        GameFiles.RejectLink(root);
        string mount = Path.GetPathRoot(root)!;
        string identity = mount;
        string format = "";
        bool readOnly = false;
        if (OperatingSystem.IsLinux())
        {
            foreach (string line in File.ReadLines("/proc/self/mountinfo"))
            {
                var fields = line.Split(' ');
                var candidate = Regex.Replace(fields[4], @"\\([0-7]{3})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 8)).ToString());
                if (candidate.Length < mount.Length || candidate != "/" && candidate != root && !root.StartsWith(candidate + "/", StringComparison.Ordinal))
                    continue;
                mount = candidate;
                identity = fields[0] + "/" + fields[2];
                format = fields[Array.IndexOf(fields, "-") + 1].ToUpperInvariant();
                readOnly = fields[5].Split(',').Contains("ro");
            }
        }
        if (OperatingSystem.IsLinux()) readOnly |= Access(root, 2) != 0;
        var drive = new DriveInfo(mount);
        if (format.Length == 0) format = drive.DriveFormat.ToUpperInvariant();
        if (OperatingSystem.IsWindows()) identity += drive.VolumeLabel + drive.TotalSize;
        return new(root, mount, format, identity, drive.AvailableFreeSpace, drive.TotalSize, readOnly);
    }

    public void Check(long bytes = 0)
    {
        var current = Inspect(Root);
        if (current.Identity != Identity || Mount != current.Mount)
            throw new IOException(L("Dispositivo alterado. Abra a pasta novamente.", "Device changed. Reopen the folder."));
        if (current.ReadOnly) throw new IOException(L("Dispositivo somente leitura.", "Read-only device."));
        if (current.Free < bytes) throw new IOException(L("Sem espaço para", "Insufficient space for") + " " + Size(bytes));
    }

    public FileStream Acquire()
    {
        Check();
        return File.Open(GameFiles.Child(Root, ".ps2iso.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
}
