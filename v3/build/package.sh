#!/usr/bin/env bash
# Packs a build folder into one file for download: a .zip on Windows, a .tar.gz on macOS
# and Linux. (GitHub's own artifact zip would lose the "executable" permission that macOS
# and Linux programs need.)
# - macOS: the program is put in "Emu68 Imager.app" so it has an icon and opens without a
#   Terminal window. It is not signed.
# - Windows and Linux: the UserFiles folders the imager looks in by default come with it, as they
#   do with the current imager, so they can be filled before the first start. (On macOS the
#   imager makes them in Documents, as the program is inside the app.)
# - Linux: the icon and a script that adds the program to the application menu go beside it.
# Usage: package.sh <folder> <name>
set -e
here="$(cd "$(dirname "$0")" && pwd)"
folder="$1"
cp "$here/PREVIEW-README.txt" "$folder/README.txt"
# Debug symbols for the native libraries: large, and testers don't need them.
rm -f "$folder"/*.pdb
if [ "$RUNNER_OS" != "macOS" ]; then
  cp -R "$here/UserFiles" "$folder/UserFiles"
fi
mkdir -p packages

if [ "$RUNNER_OS" = "macOS" ]; then
  version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$here/../src/Emu68Imager.App/Emu68Imager.App.csproj" | head -1)"
  stage="$(mktemp -d)"
  app="$stage/Emu68 Imager.app/Contents"
  mkdir -p "$app/MacOS" "$app/Resources"
  # Everything in the build folder except the readme goes inside the app; the readme sits beside it.
  find "$folder" -mindepth 1 -maxdepth 1 ! -name README.txt -exec cp -R {} "$app/MacOS/" \;
  cp "$here/icons/emu68imager.icns" "$app/Resources/emu68imager.icns"
  cat > "$app/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>Emu68 Imager</string>
  <key>CFBundleDisplayName</key><string>Emu68 Imager</string>
  <key>CFBundleIdentifier</key><string>emu68imager.v3</string>
  <key>CFBundleExecutable</key><string>Emu68Imager</string>
  <key>CFBundleIconFile</key><string>emu68imager</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>${version:-3.0.0}</string>
  <key>CFBundleVersion</key><string>${version:-3.0.0}</string>
  <key>LSMinimumSystemVersion</key><string>11.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST
  chmod +x "$app/MacOS/Emu68Imager"
  # Apple silicon Macs refuse to open a downloaded app with no signature at all ("is damaged").
  # An ad-hoc signature (no Apple account needed) makes it open like any unsigned app instead.
  codesign --force --deep --sign - "$stage/Emu68 Imager.app"
  codesign --verify --deep --strict "$stage/Emu68 Imager.app"
  cp "$folder/README.txt" "$stage/README.txt"
  tar -czf "packages/$2.tar.gz" -C "$stage" .
elif [ "$RUNNER_OS" = "Windows" ]; then
  7z a -tzip "packages/$2.zip" "./$folder/*" > /dev/null
else
  cp "$here/icons/emu68imager.png" "$folder/emu68imager.png"
  cp "$here/install-desktop-entry.sh" "$folder/install-desktop-entry.sh"
  chmod +x "$folder/install-desktop-entry.sh" "$folder/Emu68Imager"
  tar -czf "packages/$2.tar.gz" -C "$folder" .
fi
ls -l packages/
