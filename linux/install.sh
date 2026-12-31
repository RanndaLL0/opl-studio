#!/usr/bin/env bash
# Installs OPL Studio for the current user (no root needed):
#   ~/.local/share/opl-studio/       self-contained build
#   ~/.local/bin/opl-studio          launcher symlink
#   ~/.local/share/applications/        desktop entry (app menu)
# Run with --uninstall to remove it again.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DATA="${XDG_DATA_HOME:-$HOME/.local/share}"
APPDIR="$DATA/opl-studio"
BIN="$HOME/.local/bin/opl-studio"
ICON="$DATA/icons/hicolor/256x256/apps/opl-studio.png"
DESKTOP="$DATA/applications/opl-studio.desktop"

if [[ "${1:-}" == "--uninstall" ]]; then
    rm -rf "$APPDIR"
    rm -f "$BIN" "$ICON" "$DESKTOP"
    echo "OPL Studio removed."
    exit 0
fi

case "$(uname -m)" in
    x86_64)  RID=linux-x64 ;;
    aarch64) RID=linux-arm64 ;;
    *) echo "Unsupported architecture: $(uname -m)" >&2; exit 1 ;;
esac

command -v dotnet >/dev/null || { echo "dotnet not found. Install it with: sudo dnf install dotnet-sdk-10.0" >&2; exit 1; }

mkdir -p "$DATA"
WORK="$(mktemp -d "$DATA/.ps2-install.XXXXXXXX")"
trap 'rm -rf "$WORK"' EXIT
dotnet publish "$ROOT/PS2IsoManager/PS2IsoManager.csproj" -c Release -r "$RID" \
    --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -o "$WORK/app"
install -m 644 "$ROOT/LICENSE" "$WORK/app/"
if [[ -d "$APPDIR" ]]; then mv "$APPDIR" "$WORK/previous"; fi
if ! mv "$WORK/app" "$APPDIR"; then
    if [[ -d "$WORK/previous" ]]; then mv "$WORK/previous" "$APPDIR"; fi
    exit 1
fi

mkdir -p "$(dirname "$BIN")" "$(dirname "$ICON")" "$(dirname "$DESKTOP")"
ln -sf "$APPDIR/PS2IsoManager" "$BIN"
install -m 644 "$ROOT/PS2IsoManager/app-icon.png" "$ICON"
sed "s|^Exec=.*|Exec=$APPDIR/PS2IsoManager|" "$ROOT/linux/opl-studio.desktop" > "$DESKTOP"

command -v update-desktop-database >/dev/null && update-desktop-database "$DATA/applications" || true

echo
echo "Installed. Launch \"OPL Studio\" from the app menu or run: opl-studio"
