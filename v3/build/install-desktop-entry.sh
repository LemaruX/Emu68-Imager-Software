#!/usr/bin/env bash
# Adds Emu68 Imager to your application menu, using the folder this script is in.
# Run it again if you move the folder. Remove the menu entry by deleting
# ~/.local/share/applications/emu68imager.desktop
set -e
here="$(cd "$(dirname "$0")" && pwd)"
dir="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
mkdir -p "$dir"
cat > "$dir/emu68imager.desktop" <<DESKTOP
[Desktop Entry]
Type=Application
Name=Emu68 Imager
Comment=Prepare an SD card or image for an Emu68 PiStorm
Exec="$here/Emu68Imager"
Icon=$here/emu68imager.png
Terminal=false
Categories=Utility;
DESKTOP
echo "Added Emu68 Imager to your application menu."
