param(
    # Folder holding hst.imager.exe 2.0.719 (the version the current imager downloads).
    [Parameter(Mandatory)][string]$HstFolder,
    # Empty folder for the test image and script.
    [Parameter(Mandatory)][string]$WorkFolder
)
# Get-CopyFilestoDiskCommands.ps1 copies each FAT32 partition's files to "<path>\MBR\<n>", where
# n counts only the FAT32 partitions (1, 2, ...), not the partition's number on the disk.
# This sets up an MBR disk as the imager would with: 1 = Emu68 boot (FAT32), 2 = ID 76,
# 3 = a shared FAT32 data partition. The imager then copies the boot files to MBR\1 and the
# shared partition's files to MBR\2, which is the ID 76 partition.

$ErrorActionPreference = 'Stop'
$exe = Join-Path $HstFolder 'hst.imager.exe'
New-Item -ItemType Directory -Force $WorkFolder | Out-Null

function Invoke-ImagerScript([string]$Name, [string[]]$Lines) {
    $script = Join-Path $WorkFolder "$Name.txt"
    [IO.File]::WriteAllLines($script, $Lines, (New-Object Text.UTF8Encoding $false))
    "=== $Name"
    $ErrorActionPreference = 'Continue'
    $out = & $exe script $script 2>&1 | ForEach-Object { "$_" }
    $ErrorActionPreference = 'Stop'
    $out | ForEach-Object { "  $_" }
    "  exit code: $LASTEXITCODE"
}

$img = Join-Path $WorkFolder 'mbr3.img'
Remove-Item $img -ErrorAction SilentlyContinue
$boot = Join-Path $WorkFolder 'Emu68Boot'; $shared = Join-Path $WorkFolder 'Shared_1'
New-Item -ItemType Directory -Force $boot, $shared | Out-Null
Set-Content (Join-Path $boot 'config.txt') 'boot file'
Set-Content (Join-Path $shared 'shared.txt') 'shared file'

# Sizes: 40 MB boot, 120 MB ID 76, 40 MB shared, starting at sector 2048 as the imager does.
$mb = 1048576
Invoke-ImagerScript 'setup' @(
    "blank `"$img`" $(300 * $mb)"
    "mbr init `"$img`""
    "mbr part add `"$img`" 0xB $(40 * $mb) --start-sector 2048"
    "mbr part format `"$img`" 1 Emu68Boot"
    "mbr part add `"$img`" 0x76 $(120 * $mb) --start-sector $(2048 + 40 * 2048)"
    "mbr part add `"$img`" 0xB $(40 * $mb) --start-sector $(2048 + 160 * 2048)"
    "mbr part format `"$img`" 3 Shared_1"
    "rdb init `"$img\mbr\2`""
)

# The two copy commands as the imager builds them (MBRNumber 1 and 2).
Invoke-ImagerScript 'copy' @(
    "fs copy `"$boot\*`" `"$img\MBR\1`" --makedir TRUE --recursive TRUE --uaemetadata UaeFsDb --force TRUE"
    "fs copy `"$shared\*`" `"$img\MBR\2`" --makedir TRUE --recursive TRUE --uaemetadata UaeFsDb --force TRUE"
)

Invoke-ImagerScript 'check' @(
    "fs dir `"$img\mbr\1`""
    "fs dir `"$img\mbr\3`""
)
