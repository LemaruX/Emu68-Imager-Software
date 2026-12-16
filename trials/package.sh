#!/usr/bin/env bash
# Packs a build folder into one file for download: a .zip on Windows, a .tar.gz on macOS
# and Linux. (GitHub's own artifact zip would lose the file links and "executable"
# permissions that macOS and Linux apps need.)
# Usage: package.sh <folder> <name>
set -e
mkdir -p packages
if [ "$RUNNER_OS" = "Windows" ]; then
  7z a -tzip "packages/$2.zip" "./$1/*" > /dev/null
else
  tar -czf "packages/$2.tar.gz" -C "$1" .
fi
ls -l packages/
