namespace PS2IsoManager.Models;

public enum GameSource { UlCfg, Iso, Zso }

public class GameEntry
{
    public string DisplayName { get; set; } = string.Empty;
    public string GameId { get; set; } = string.Empty;
    public byte ChunkCount { get; set; }
    public MediaType Media { get; set; }
    public GameSource Source { get; set; } = GameSource.UlCfg;
    public string? IsoFileName { get; set; }
    public long Size { get; set; }
    public string? Cover { get; set; }
    public List<string> Issues { get; } = [];
    public bool Direct => Source != GameSource.UlCfg;
    public string Format => Source switch { GameSource.Iso => "ISO", GameSource.Zso => "ZSO", _ => "USBExtreme" };
    public string Region => GameId.Length < 4 ? "—" : GameId[2] switch
    {
        'U' => "NTSC-U", 'E' => "PAL", 'P' or 'K' => "NTSC-J", _ => "—"
    };
}
