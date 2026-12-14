#!/usr/bin/env bash
# Builds Vision.app (Apple Silicon) from source. Works on macOS and, for an unsigned preview, on Linux.
#
#   build/macos/make-app.sh [output-dir]          → <output-dir>/Vision.app and Vision-macos-arm64.zip
#
# Signing (on a Mac, with your Developer ID) is a separate step — see docs/macos.md.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="${1:-$ROOT/artifacts/macos}"
RID="${RID:-osx-arm64}"
VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/Directory.Build.props")"
PUBLISH="$OUT/publish"
APP="$OUT/Vision.app"

export AVALONIA_TELEMETRY_OPTOUT=1
rm -rf "$PUBLISH" "$APP"
dotnet publish "$ROOT/src/Vision.App" -c Release -r "$RID" -o "$PUBLISH"

mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$APP/Contents/libs"

# Code (executable, managed assemblies, native libraries) → Contents/MacOS; data → Contents/Resources.
cp -R "$PUBLISH"/. "$APP/Contents/MacOS/"
mv "$APP/Contents/MacOS/Assets" "$APP/Contents/Resources/Assets"
rm -f "$APP/Contents/MacOS/"*.pdb

# The community OpenCV build links its helper dylibs as @executable_path/../libs/…, i.e. Contents/libs.
for lib in "$APP/Contents/MacOS/"lib*.dylib; do
    name="$(basename "$lib")"
    case "$name" in
        libfreetype*|libharfbuzz.0*|libhdf5*|libsz*|libdc1394*|libomp*|libglib*|libintl*|libpcre2*|libpng16*|libgraphite2*)
            mv "$lib" "$APP/Contents/libs/" ;;
    esac
done

sed "s/__VERSION__/$VERSION/g" "$ROOT/build/macos/Info.plist" > "$APP/Contents/Info.plist"
printf 'APPL????' > "$APP/Contents/PkgInfo"

ICON_SRC="$ROOT/src/Vision.App/Assets/appicon.png"
if command -v iconutil >/dev/null; then
    set_dir="$OUT/Vision.iconset"; rm -rf "$set_dir"; mkdir -p "$set_dir"
    for s in 16 32 128 256; do
        sips -z $s $s "$ICON_SRC" --out "$set_dir/icon_${s}x${s}.png" >/dev/null
        sips -z $((s*2)) $((s*2)) "$ICON_SRC" --out "$set_dir/icon_${s}x${s}@2x.png" >/dev/null
    done
    iconutil -c icns "$set_dir" -o "$APP/Contents/Resources/Vision.icns"; rm -rf "$set_dir"
elif command -v png2icns >/dev/null; then
    png2icns "$APP/Contents/Resources/Vision.icns" "$ICON_SRC" >/dev/null
fi

chmod +x "$APP/Contents/MacOS/Vision"

# On a Mac, seal the bundle with an ad-hoc signature so it runs locally without a Developer ID.
if command -v codesign >/dev/null && [ -z "${SIGN_IDENTITY:-}" ]; then
    codesign --force --deep --sign - "$APP"
elif command -v codesign >/dev/null; then
    # Developer ID: sign inside-out (nested dylibs first, then the bundle) with hardened runtime.
    find "$APP/Contents/MacOS" "$APP/Contents/libs" -name '*.dylib' -print0 |
        xargs -0 codesign --force --options runtime --timestamp --sign "$SIGN_IDENTITY"
    codesign --force --options runtime --timestamp \
        --entitlements "$ROOT/build/macos/Vision.entitlements" --sign "$SIGN_IDENTITY" "$APP"
fi

( cd "$OUT" && rm -f Vision-macos-arm64.zip && \
  if command -v ditto >/dev/null; then ditto -c -k --keepParent Vision.app Vision-macos-arm64.zip; \
  else zip -qry Vision-macos-arm64.zip Vision.app; fi )
rm -rf "$PUBLISH"
echo "Built $APP"
echo "      $OUT/Vision-macos-arm64.zip"
