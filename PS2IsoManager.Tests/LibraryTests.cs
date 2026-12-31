using System.IO.Compression;
using System.Text;
using PS2IsoManager.Models;
using PS2IsoManager.Services;
using PS2IsoManager.ViewModels;
using Xunit;

namespace PS2IsoManager.Tests;

public sealed class LibraryTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("opl-test-");
    private string Root => _folder.FullName;
    private string Cfg => Path.Combine(Root, "ul.cfg");
    private StorageTarget Target => StorageTarget.Inspect(Root);
    private const string Id = "SLUS_202.65";
    private static GameEntry Entry(string title = "A", byte parts = 1) =>
        new() { GameId = Id, Media = MediaType.DVD, DisplayName = title, ChunkCount = parts };

    internal static string Image(string root, string name = "Demo", string id = Id)
    {
        var data = new byte[48 * 2048];
        var rand = new Random(301);
        rand.NextBytes(data.AsSpan(24 * 2048));
        int pvd = 16 * 2048;
        data[pvd] = 1;
        Encoding.ASCII.GetBytes("CD001").CopyTo(data, pvd + 1);
        BitConverter.GetBytes(19).CopyTo(data, pvd + 158);
        BitConverter.GetBytes(2048).CopyTo(data, pvd + 166);
        int rootStart = 19 * 2048;
        data[rootStart] = 46;
        BitConverter.GetBytes(20).CopyTo(data, rootStart + 2);
        var boot = Encoding.ASCII.GetBytes($"BOOT2 = cdrom0:\\{id};1");
        BitConverter.GetBytes(boot.Length).CopyTo(data, rootStart + 10);
        data[rootStart + 32] = 12;
        Encoding.ASCII.GetBytes("SYSTEM.CNF;1").CopyTo(data, rootStart + 33);
        boot.CopyTo(data, 20 * 2048);
        string file = Path.Combine(root, name + ".iso");
        File.WriteAllBytes(file, data);
        return file;
    }

    [Fact]
    public void DuplicateIdCannotRemoveTheWrongEntry()
    {
        UlCfgService.WriteAll(Cfg, [Entry(), Entry("B")]);
        Assert.Throws<InvalidDataException>(() => UlCfgService.DeleteEntry(Cfg, Id));
        Assert.Equal(2, UlCfgService.ReadAll(Cfg).Count);
        UlCfgService.DeleteEntry(Cfg, Id, Entry("B"));
        Assert.Equal("A", Assert.Single(UlCfgService.ReadAll(Cfg)).DisplayName);
        Assert.Equal(128, new FileInfo(Cfg + ".bak").Length);
    }

    [Fact]
    public void CorruptionDisablesWriting()
    {
        UlCfgService.WriteAll(Cfg, [Entry()]);
        using (var file = File.Open(Cfg, FileMode.Append)) file.Write([1,2,3,4]);
        var data = File.ReadAllBytes(Cfg);
        Assert.False(LibraryService.Scan(Root).CanEdit);
        Assert.Throws<InvalidDataException>(() => UlCfgService.RenameEntry(Cfg, Id, "B"));
        Assert.Equal(data, File.ReadAllBytes(Cfg));
    }

    [Fact]
    public void RenamePreservesUnknownBytesAndBacksUp()
    {
        UlCfgService.WriteAll(Cfg, [Entry()]);
        var data = File.ReadAllBytes(Cfg);
        data[61] = 0xEB;
        File.WriteAllBytes(Cfg, data);
        string name = new('a', 32);
        UlCfgService.RenameEntry(Cfg, Id, name);
        Assert.Equal(name, Assert.Single(UlCfgService.ReadAll(Cfg)).DisplayName);
        Assert.Equal(data, File.ReadAllBytes(Cfg + ".bak"));
        Assert.Equal(data[32..], File.ReadAllBytes(Cfg)[32..]);
        Assert.Throws<InvalidDataException>(() => UlCfgService.RenameEntry(Cfg, Id, "Ação"));
        Assert.Equal("Acao", GameFiles.Suggest("Ação", true));
    }

    [Fact]
    public async Task EarlierFilesSurviveCancellationAndCollisions()
    {
        var source = Image(Root);
        string dest = Path.Combine(_folder.CreateSubdirectory("DVD").FullName, Id + ".Demo.iso");
        File.WriteAllText(dest, "original");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => IsoSplitterService.CopyIsoAsync(source, Root,
            "Demo", Id, MediaType.DVD, ct: new CancellationToken(true)));
        await Assert.ThrowsAsync<IOException>(() => IsoSplitterService.CopyIsoAsync(source, Root, "Demo", Id, MediaType.DVD));
        Assert.Equal("original", File.ReadAllText(dest));
    }

    private sealed class ProgressCallback(Action<double> callback) : IProgress<double>
    {
        public void Report(double value) => callback(value);
    }

    [Fact]
    public async Task CancellationDuringCopyDoesNotRegisterGame()
    {
        using var stop = new CancellationTokenSource();
        var progress = new ProgressCallback(_ => stop.Cancel());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => IsoSplitterService.ImportAsync(
            Image(Root), Target, Entry(), true, progress, stop.Token));
        Assert.Empty(Directory.GetFiles(Root, "ul.*"));
        Assert.Empty(Directory.GetFiles(Root, "*.tmp"));
    }

    [Fact]
    public void RenameChecksAllParts()
    {
        string[] before = GameFiles.Parts(Root, "A", Id, 2);
        string[] after = GameFiles.Parts(Root, "B", Id, 2);
        foreach (var path in before) File.WriteAllText(path, "original");
        File.WriteAllText(after[1], "existing");
        Assert.Throws<IOException>(() => IsoSplitterService.RenameChunks(Root, "A", "B", Id, 2));
        Assert.All(before, p => Assert.True(File.Exists(p)));
        Assert.False(File.Exists(after[0]));
        Assert.Equal("existing", File.ReadAllText(after[1]));
    }

    [Fact]
    public void FailureToUpdateCatalogueRollsBackFiles()
    {
        var game = Entry();
        UlCfgService.WriteAll(Cfg, [game]);
        string part = GameFiles.Paths(Root, game).Single();
        File.WriteAllText(part, "demo");
        Directory.CreateDirectory(Cfg + ".bak");
        Assert.ThrowsAny<IOException>(() => IsoSplitterService.Rename(Target, game, "Next"));
        Assert.Equal("demo", File.ReadAllText(part));
        Assert.ThrowsAny<IOException>(() => IsoSplitterService.Delete(Target, game));
        Assert.Equal("demo", File.ReadAllText(part));
        Assert.Equal("A", UlCfgService.ReadAll(Cfg).Single().DisplayName);
    }

    [Fact]
    public async Task InvalidNamesNeverCreateOutput()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => IsoSplitterService.CopyIsoAsync(
            Image(Root), Root, "Game", "../outside", MediaType.DVD));
        Assert.Throws<InvalidDataException>(() => GameFiles.Child(Root, "../Other"));
        if (OperatingSystem.IsLinux())
        {
            Directory.CreateSymbolicLink(Path.Combine(Root, "DVD"), Root);
            Assert.Throws<IOException>(() => LibraryService.Scan(Root));
        }
    }

    [Theory]
    [InlineData("VFAT", 4294967295L, CopyMode.Auto, false)]
    [InlineData("VFAT", 4294967296L, CopyMode.Auto, true)]
    [InlineData("VFAT", 4294967296L, CopyMode.Direct, true)]
    [InlineData("EXFAT", 5500000000L, CopyMode.Auto, false)]
    [InlineData("EXT4", 5500000000L, CopyMode.Auto, true)]
    [InlineData("EXT4", 5500000000L, CopyMode.Direct, false)]
    [InlineData("EXT4", 3600L, CopyMode.Split, true)]
    public void ChooseFormat(string format, long size, CopyMode mode, bool split)
    {
        Assert.Equal(split, (Target with {Format = format}).Split(size, mode));
    }

    [Fact]
    public void ScanUsesFileSizesAndReportsAnomalies()
    {
        var dvd = _folder.CreateSubdirectory("DVD").FullName;
        var art = _folder.CreateSubdirectory("ART").FullName;
        using (var big = File.Create(Path.Combine(dvd, $"{Id}.Game.ISO"))) big.SetLength(3L << 30);
        File.WriteAllText(Path.Combine(art, $"{Id}_COV.JPG"), "image");
        UlCfgService.WriteAll(Cfg, [Entry()]);
        File.WriteAllText(Path.Combine(Root, "ul.00000000.SLES_000.00.00"), "part");
        var lib = LibraryService.Scan(Root);
        var iso = lib.Games.Single(g => g.Direct);
        Assert.Equal(3L << 30, iso.Size);
        Assert.NotNull(new GameEntryViewModel(iso, false).CoverPath);
        Assert.Equal(4, lib.Problems.Count);
        Assert.Equal(2, lib.Games.Count);
    }

    [Fact]
    public void PlanPreventsDuplicateImports()
    {
        var plan = new ImportPlan(LibraryService.Scan(Root), [Image(Root), Image(Root, "Other")]);
        Assert.True(plan.Ready);
        Assert.False(plan.Items[1].Include);
        plan.Items[1].Include = true;
        Assert.False(plan.Ready);
        plan.Items[1].Id = "slus_000.00";
        Assert.True(plan.Ready);
        plan.Items[1].Title = "Jogo de ação";
        plan.Mode = (int)CopyMode.Split;
        Assert.False(plan.Ready);
    }

    [Fact]
    public async Task UsbExtremeRoundTrip()
    {
        string original = Image(Root);
        var game = Entry();
        await IsoSplitterService.ImportAsync(original, Target, game, true, null, default);
        var read = Assert.Single(LibraryService.Scan(Root).Games);
        var merged = Path.Combine(Root, "out.iso");
        DiscImage.Export(GameFiles.Paths(Root, read), merged, false, false, null, default);
        Assert.Equal(File.ReadAllBytes(original), File.ReadAllBytes(merged));
        IsoSplitterService.Rename(Target, read, "Game");
        IsoSplitterService.Delete(Target, UlCfgService.ReadAll(Cfg).Single());
        Assert.Empty(UlCfgService.ReadAll(Cfg));
        Assert.True(File.Exists(original));
    }

    [Fact]
    public void ZsoRoundTripSupportsPlainAndCompressedBlocks()
    {
        string input = Image(Root);
        string zso = Path.ChangeExtension(input, ".zso");
        string restored = Path.Combine(Root, "restored.iso");
        Assert.Equal(Id, Iso9660Reader.ExtractGameId(input));
        DiscImage.Export([input], zso, true, false, null, default);
        Assert.True(new FileInfo(zso).Length < new FileInfo(input).Length);
        Assert.Equal(Id, Iso9660Reader.ExtractGameId(zso));
        DiscImage.Export([zso], restored, false, true, null, default);
        Assert.Equal(File.ReadAllBytes(input), File.ReadAllBytes(restored));
        Assert.Throws<IOException>(() => DiscImage.Export([zso], restored, false, true, null, default));
    }

    [Fact]
    public void BackupPreservesIndexAndMemoryCard()
    {
        UlCfgService.WriteAll(Cfg, [Entry()]);
        File.WriteAllText(Path.Combine(_folder.CreateSubdirectory("VMC").FullName, "card.bin"), "example");
        string output = Path.Combine(Root, "backup.zip");
        BackupService.Create(Root, output, default);
        using var zip = ZipFile.OpenRead(output);
        Assert.Equal(64, zip.GetEntry("ul.cfg")!.Length);
        Assert.Equal(7, zip.GetEntry("VMC/card.bin")!.Length);
    }

    [Theory]
    [InlineData("Demo", "247F2C0A")]
    [InlineData("12345678901234567890123456789012", "9A86B8B2")]
    public void CrcVectors(string name, string expected) => Assert.Equal(expected, OplCrc32.ComputeHex(name));

    [Fact]
    public void RecoveryRequiresPartsAndKeepsDamagedBytes()
    {
        var game = Entry();
        UlCfgService.WriteAll(Cfg + ".bak", [game]);
        File.WriteAllBytes(Cfg, [42]);
        Assert.Throws<InvalidDataException>(() => UlCfgService.PreviewRecovery(Target));
        File.WriteAllBytes(GameFiles.Paths(Root, game).Single(), [77]);
        var preview = UlCfgService.PreviewRecovery(Target);
        UlCfgService.Recover(Target, preview);
        Assert.Equal(Id, Assert.Single(UlCfgService.ReadAll(Cfg)).GameId);
        Assert.Equal(new byte[] { 42 }, File.ReadAllBytes(Directory.GetFiles(Root, "*.damaged-*").Single()));
    }

    [Fact]
    public void CfgPreservesPreviousAndRefusesStaleEdit()
    {
        var first = GameConfig.Load(Target, Id);
        first.Write(Target, "Name=Demo");
        var edited = GameConfig.Load(Target, Id);
        edited.Write(Target, "Name=Other");
        Assert.Equal("Name=Demo", File.ReadAllText(Path.Combine(Root, "CFG", Id + ".cfg.bak")));
        Assert.Throws<IOException>(() => edited.Write(Target, "Name=Third"));
        Assert.Throws<InvalidDataException>(() => edited.Write(Target, "invalid line"));
        Assert.Equal("Name=Other", GameConfig.Load(Target, Id).Original);
    }

    [Fact]
    public void TargetChecksSpaceMountIdentityAndWriterLock()
    {
        Assert.Throws<IOException>(() => Target.Check(long.MaxValue));
        Assert.Throws<IOException>(() => (Target with { Identity = "gone" }).Check());
        using var lease = Target.Acquire();
        Assert.Throws<IOException>(() => { using var other = Target.Acquire(); });
    }

    [Fact]
    public async Task DirectCopyRenameAndDeleteLeaveSourceUntouched()
    {
        var input = Image(Root);
        var game = Entry();
        game.Source = GameSource.Iso;
        await IsoSplitterService.ImportAsync(input, Target, game, true, null, default);
        Assert.False(File.Exists(Cfg));
        Assert.Equal(File.ReadAllBytes(input), File.ReadAllBytes(GameFiles.Paths(Root, game).Single()));
        IsoSplitterService.Rename(Target, game, "Ação");
        var renamed = Assert.Single(LibraryService.Scan(Root, true).Games);
        Assert.Equal("Ação", renamed.DisplayName);
        IsoSplitterService.Delete(Target, renamed);
        Assert.Empty(LibraryService.Scan(Root).Games);
        Assert.True(File.Exists(input));
    }

    [Fact]
    public async Task DetectsModifiedBytesAtSameSize()
    {
        string input = Image(Root);
        var bytes = File.ReadAllBytes(input);
        bytes[42] ^= 1;
        using var changed = new MemoryStream(bytes);
        await Assert.ThrowsAsync<InvalidDataException>(() => IsoSplitterService.CompareAsync(changed, [input], null, default));
    }

    [Fact]
    public void BadZsoShouldNotLeavePartialExport()
    {
        string input = Path.Combine(Root, "input.zso");
        File.WriteAllText(input, "not a real image");
        string dest = Path.Combine(Root, "dest.iso");
        Assert.Throws<InvalidDataException>(() => DiscImage.Export([input], dest, false, true, null, default));
        Assert.False(File.Exists(dest));
        Assert.Empty(Directory.GetFiles(Root, "*.tmp"));
    }

    [Fact]
    [Trait("Category", "Large")]
    public async Task RealChunkBoundaryKeepsTail()
    {
        var source = Image(Root);
        using (var stream = File.OpenWrite(source))
        {
            stream.Position = IsoSplitterService.ChunkSize;
            stream.Write("tail"u8);
        }
        var game = Entry();
        await IsoSplitterService.ImportAsync(source, Target, game, true, null, default);
        var parts = GameFiles.Paths(Root, game);
        Assert.Equal(2, parts.Length);
        Assert.Equal(IsoSplitterService.ChunkSize, new FileInfo(parts[0]).Length);
        Assert.Equal("tail", File.ReadAllText(parts[1]));
        Assert.Equal(IsoSplitterService.ChunkSize + 4, Assert.Single(LibraryService.Scan(Root).Games).Size);
    }

    public void Dispose() => _folder.Delete(true);
}
