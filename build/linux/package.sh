#!/usr/bin/env bash
# Builds a self-contained Linux x64 package: artifacts/linux/Vision-linux-x64.tar.gz
# Contents: the app, install.sh (per-user install + menu entry) and a .desktop file.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="${1:-$ROOT/artifacts/linux}"
STAGE="$OUT/Vision"

export AVALONIA_TELEMETRY_OPTOUT=1
rm -rf "$STAGE"
dotnet publish "$ROOT/src/Vision.App" -c Release -r linux-x64 -o "$STAGE"
rm -f "$STAGE"/*.pdb
cp "$ROOT/src/Vision.App/Assets/appicon.png" "$STAGE/vision.png"
cp "$ROOT/build/linux/vision.desktop" "$ROOT/build/linux/install.sh" "$STAGE/"
chmod +x "$STAGE/Vision" "$STAGE/install.sh"

( cd "$OUT" && tar -czf Vision-linux-x64.tar.gz Vision )
echo "Built $OUT/Vision-linux-x64.tar.gz"
