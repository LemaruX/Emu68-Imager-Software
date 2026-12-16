#!/usr/bin/env bash
# Packs a build folder into one file for download: a .zip on Windows, a .tar.gz on macOS
# and Linux. (GitHub's own artifact zip would lose the "executable" permission that macOS
# and Linux programs need.)
# Usage: package.sh <folder> <name>
set -e
cp "$(dirname "$0")/PREVIEW-README.txt" "$1/README.txt"
# Debug symbols for the native libraries: large, and testers don't need them.
rm -f "$1"/*.pdb
mkdir -p packages
if [ "$RUNNER_OS" = "Windows" ]; then
  7z a -tzip "packages/$2.zip" "./$1/*" > /dev/null
else
  tar -czf "packages/$2.tar.gz" -C "$1" .
fi
ls -l packages/
