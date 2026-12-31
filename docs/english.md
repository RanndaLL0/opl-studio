# OPL Studio for Linux

[Download beta 1](https://github.com/RanndaLL0/opl-studio/releases/tag/v1.4.0-beta.1) · [Website](https://ranndall0.github.io/opl-studio/?lang=en) · [Português](../README.md) · [USBExtreme layout](usbextreme.md)

Free, independent Linux adaptation of [PS2 ISO Manager](https://github.com/imadali120/PS2IsoManager) for [Open PS2 Loader](https://github.com/ps2homebrew/Open-PS2-Loader). This beta uses .NET 10 and Avalonia. Start with a copy of your library. The maintainer has run a hardware test. Coverage by device and OPL revision is still being documented.

![Linux library with test data](../images/linux-library-en.png)

## Getting started

Choose an RPM for Fedora, a DEB for Debian or Ubuntu, an AppImage, a Flatpak bundle or the portable archive. The beta packages include .NET and are unsigned. Check each package with its accompanying SHA-256 file. The Flatpak needs the Freedesktop 25.08 runtime and access to removable storage. For a portable install, extract the archive to a new folder and run `opl-studio/PS2IsoManager`.

1. Mount your device in Linux. Select **Open folder** and choose the root of the drive or a local staging folder.
2. Run **Diagnostics** before making changes. **Back up data** saves the current and previous catalogue and files directly under CFG and VMC. Keep a separate copy of game files and artwork.
3. Drop ISO or ZSO files on the window. Review the media type, ID, title, available space and proposed action. CD or DVD is estimated from the image size. Duplicates and images without an internal ID start unchecked.
4. Automatic mode uses direct files on exFAT and CIFS. On FAT32 or unknown folders it splits ISOs larger than 4 GiB minus one byte into 1 GiB USBExtreme parts. Choose a different profile when preparing a folder for another drive. [OPL supports exFAT from 1.2.0 beta rev1880](https://github.com/ps2homebrew/Open-PS2-Loader#usbmx4sioilink).
5. Keep byte comparison enabled to verify copies. Cancelling stops the queue and keeps completed games. Run diagnostics again and eject the drive in Linux.

## Library tools

Search by name or ID, sort by size or region, mark favorites, filter and export the visible list to CSV. Use **Copy ISO and ZSO** to review direct images for transfer to a second library. Export USBExtreme games to ISO first. ISO to ZSO conversion uses LZ4 with 2048-byte sectors. The CRC displayed for USBExtreme is based on the title. Use **Compare** to check actual file bytes.

![Grid view](../images/linux-grid-en.png)

Import local artwork or fetch missing covers. Cover downloads use the ps2-covers GitHub repository. Title lookup uses PSX Data Center. Both send the requested game ID to the relevant provider. Library operations work offline.

**Edit CFG** edits game settings as text and saves the previous file as `.cfg.bak`. A damaged `ul.cfg` blocks library edits. Diagnostics can restore a valid `ul.cfg.bak` with existing parts after confirmation while retaining the damaged file. Deletion permanently removes game files. The catalogue backup alone cannot restore them.

Use Ctrl+O to import, F2 to rename, F5 to refresh and Ctrl+Delete to request deletion. The last error and settings are stored in the PS2IsoManager folder under XDG_DATA_HOME.

## Build

From the solution folder, run `dotnet test -c Release` and `dotnet run --project PS2IsoManager` with the .NET 10 SDK. The full suite temporarily writes over 1 GiB. Use `dotnet test --filter 'Category!=Large'` for the smaller suite. Run `linux/package.sh portable` to build a self-contained archive. Other targets are rpm, deb, appimage and flatpak. See the [build table](../README.md#compilar-e-testar) for dependencies.

Use `opl-studio --check /path/to/library` for a read-only check. Exit codes are 0 for a clean structural scan, 1 for reported problems and 2 for a read failure.

[MIT license](../LICENSE)
