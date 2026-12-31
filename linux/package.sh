#!/usr/bin/env bash
# Build locally, without installing or publishing anything.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
PROJECT=PS2IsoManager/PS2IsoManager.csproj
FORMAT="${1:-portable}"
VERSION="${2:-$(dotnet msbuild "$PROJECT" -getProperty:Version -nologo)}"
[[ $VERSION =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[a-zA-Z0-9.]+)?$ ]] || { echo "Invalid version" >&2; exit 1; }
case "$(uname -m)" in
    x86_64) RID=linux-x64; DEBARCH=amd64 ;;
    aarch64) RID=linux-arm64; DEBARCH=arm64 ;;
    *) echo "Unsupported architecture" >&2; exit 1 ;;
esac
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
OUT="$ROOT/dist"
mkdir -p "$OUT"
APP="$WORK/opl-studio"
BASE="$OUT/OPL-Studio-$VERSION-$RID"
dotnet publish "$PROJECT" -c Release -r "$RID" --self-contained true \
    -p:DebugType=None -p:Version="$VERSION" -o "$APP"
rm -f "$APP/libcoreclrtraceptprovider.so"
chmod -R a+rX "$APP"
install -m644 LICENSE "$APP/LICENSE"
"$APP/PS2IsoManager" --version

install_desktop() {
    local prefix="$1" name="$2"
    local meta="$prefix/share/metainfo/io.github.ranndall0.OPLStudio.metainfo.xml"
    install -Dm644 linux/opl-studio.metainfo.xml "$meta"
    sed -i "s/opl-studio.desktop/$name.desktop/" "$meta"
    install -Dm644 PS2IsoManager/app-icon.png "$prefix/share/icons/hicolor/256x256/apps/$name.png"
    install -Dm644 linux/opl-studio.desktop "$prefix/share/applications/$name.desktop"
    sed -i "s/^Icon=.*/Icon=$name/" "$prefix/share/applications/$name.desktop"
}

case "$FORMAT" in
    portable)
        FILE="$BASE.tar.gz"
        tar -C "$WORK" -czf "$FILE" opl-studio
        ;;
    rpm)
        command -v rpmbuild >/dev/null || { echo "Install rpm-build first" >&2; exit 1; }
        rpmbuild -bb linux/opl-studio.spec --define "_topdir $WORK/rpmbuild" \
            --define "_sourcedir $ROOT" --define "publishdir $APP" --define "pkgversion ${VERSION%%-*}"
        RPM=("$WORK"/rpmbuild/RPMS/*/*.rpm)
        FILE="$OUT/$(basename "${RPM[0]}")"
        cp "${RPM[0]}" "$FILE"
        ;;
    appimage)
        DIR="$WORK/AppDir"
        mkdir -p "$DIR/usr/bin"
        mv "$APP" "$DIR/usr/lib"
        install_desktop "$DIR/usr" opl-studio
        install -m644 linux/opl-studio.desktop PS2IsoManager/app-icon.png "$DIR/"
        mv "$DIR/app-icon.png" "$DIR/opl-studio.png"
        printf '%s\n' '#!/bin/sh' 'exec "$(dirname "$0")/../lib/PS2IsoManager" "$@"' > "$DIR/usr/bin/opl-studio"
        printf '%s\n' '#!/bin/sh' 'exec "$APPDIR/usr/bin/opl-studio" "$@"' > "$DIR/AppRun"
        chmod +x "$DIR/AppRun" "$DIR/usr/bin/opl-studio"
        FILE="$BASE.AppImage"
        args=()
        if [[ -n "${APPIMAGE_RUNTIME:-}" ]]; then args+=(--runtime-file "$APPIMAGE_RUNTIME"); fi
        ARCH="$(uname -m)" "${APPIMAGETOOL:-appimagetool}" "${args[@]}" "$DIR" "$FILE"
        ;;
    flatpak)
        ID=io.github.ranndall0.OPLStudio
        DIR="$WORK/flatpak"
        flatpak build-init "$DIR" "$ID" org.freedesktop.Platform org.freedesktop.Platform 25.08
        mkdir -p "$DIR/files/bin"
        mv "$APP" "$DIR/files/manager"
        ln -s ../manager/PS2IsoManager "$DIR/files/bin/opl-studio"
        install_desktop "$DIR/files" "$ID"
        flatpak build-finish --command=opl-studio --share=ipc --socket=x11 --share=network \
            --device=dri --filesystem=/run/media --filesystem=/media "$DIR"
        flatpak build-export "$WORK/repo" "$DIR" beta
        FILE="$BASE.flatpak"
        flatpak build-bundle "$WORK/repo" "$FILE" "$ID" beta
        ;;
    deb)
        PREFIX="$WORK/data/usr"
        mkdir -p "$PREFIX/lib" "$PREFIX/bin" "$WORK/control"
        mv "$APP" "$PREFIX/lib/opl-studio"
        ln -s ../lib/opl-studio/PS2IsoManager "$PREFIX/bin/opl-studio"
        install_desktop "$PREFIX" opl-studio
        install -Dm644 LICENSE "$PREFIX/share/doc/opl-studio/copyright"
        cat > "$WORK/control/control" <<CONTROL
Package: opl-studio
Version: ${VERSION/-/\~}-1
Architecture: $DEBARCH
Maintainer: RanndaLL0 <132492020+RanndaLL0@users.noreply.github.com>
Section: utils
Priority: optional
Depends: libc6, libstdc++6, libgcc-s1, libfontconfig1, libx11-6, libice6, libsm6, libssl3 | libssl3t64, libicu70 | libicu72 | libicu74 | libicu76 | libicu77 | libicu78, zlib1g
Homepage: https://ranndall0.github.io/opl-studio/
Description: OPL Studio library manager for Open PS2 Loader
CONTROL
        printf '2.0\n' > "$WORK/debian-binary"
        tar -C "$WORK/control" --owner=0 --group=0 -czf "$WORK/control.tar.gz" .
        tar -C "$WORK/data" --owner=0 --group=0 -czf "$WORK/data.tar.gz" .
        FILE="$BASE.deb"
        (cd "$WORK" && ar rcs "$FILE" debian-binary control.tar.gz data.tar.gz)
        ;;
    *) echo "Usage: $0 [portable|rpm|appimage|flatpak|deb] [version]" >&2; exit 1 ;;
esac
(cd "$OUT" && sha256sum "$(basename "$FILE")" > "$FILE.sha256")
echo "$FILE"
