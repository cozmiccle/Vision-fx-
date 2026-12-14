#!/usr/bin/env bash
# Installs Vision for the current user (~/.local/share/vision) and adds it to the app menu.
# Optional: sets up the "Vision Camera" virtual camera (needs sudo, see the end of this script).
set -euo pipefail

SRC="$(cd "$(dirname "$0")" && pwd)"
DEST="${XDG_DATA_HOME:-$HOME/.local/share}/vision"
APPS="${XDG_DATA_HOME:-$HOME/.local/share}/applications"

mkdir -p "$DEST" "$APPS" "$HOME/.local/bin"
cp -R "$SRC"/. "$DEST/"
ln -sf "$DEST/Vision" "$HOME/.local/bin/vision"
sed "s|@DIR@|$DEST|g" "$SRC/vision.desktop" > "$APPS/vision.desktop"
command -v update-desktop-database >/dev/null && update-desktop-database "$APPS" || true
echo "Installed to $DEST (run: vision)"

if ! lsmod 2>/dev/null | grep -q '^v4l2loopback'; then
    cat <<'MSG'

Virtual camera: Vision writes to a v4l2loopback device. To set it up (Debian/Ubuntu shown):

  sudo apt install v4l2loopback-dkms
  sudo modprobe v4l2loopback devices=1 video_nr=10 card_label="Vision Camera" exclusive_caps=1

To load it at every boot:

  echo v4l2loopback | sudo tee /etc/modules-load.d/vision.conf
  echo 'options v4l2loopback devices=1 video_nr=10 card_label="Vision Camera" exclusive_caps=1' \
      | sudo tee /etc/modprobe.d/vision.conf

Without it, the OBS stream (http://127.0.0.1:8090/) still works.
MSG
fi
