# USBExtreme format notes

### USBExtreme / OPL Format

This layout applies to USBExtreme imports. Direct ISO and ZSO files live under CD or DVD.

| Component | Description |
|-----------|-------------|
| `ul.cfg` | Binary file with 64-byte records for each game |
| `ul.{CRC32}.{GAME_ID}.XX` | Split chunk files (1 GiB each) |
| `ART/{GAME_ID}_COV.jpg` | Cover art (optional) |

### ul.cfg Record Layout (64 bytes)

| Offset | Size | Field |
|--------|------|-------|
| `0x00` | 32 | Display name (ASCII, null-padded) |
| `0x20` | 15 | `ul.` + Game ID (null-padded) |
| `0x2F` | 1 | Number of chunk files |
| `0x30` | 1 | Media type (`0x12` = CD, `0x14` = DVD) |
| `0x35` | 1 | `0x08` (USBExtreme magic byte) |

### OPL CRC32

OPL uses a **non-standard CRC32** for naming chunk files. The key differences from standard CRC32:

- Polynomial: `0x04C11DB7`
- **Inverted branching**: XOR when MSB is *not* set (opposite of normal)
- Table indexed with `table[255 - i]` instead of `table[i]`
- Processes `strlen(name) + 1` bytes from a 32-byte null-padded buffer

This must match exactly or OPL won't find your games.

### ISO9660 Game ID Extraction

The app reads the ISO's Primary Volume Descriptor (sector 16), navigates the root directory to find `SYSTEM.CNF`, and parses the `BOOT2` line to extract the game ID:

```
BOOT2 = cdrom0:\SLUS_202.65;1
                 ^^^^^^^^^^^
                 Game ID extracted
```
