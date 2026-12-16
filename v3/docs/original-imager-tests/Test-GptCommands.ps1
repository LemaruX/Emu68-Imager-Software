param(
    # Folder holding hst.imager.exe 2.0.719 (the version the current imager downloads; sheet row HST-Imager, 2.3 to 9.9).
    [Parameter(Mandatory)][string]$HstFolder,
    # Empty folder for the test image and script.
    [Parameter(Mandatory)][string]$WorkFolder
)
# Runs the disk commands the current imager builds for a GPT disk, written the way
# Get-DiskStructurestoMBRGPTDiskorImageCommands.ps1 writes them, through "hst.imager script" as
# Start-HSTCommands.ps1 does. Then runs the same steps for MBR to show the MBR form works.
#
# The imager builds, for every disk type:
#   "<type> part add <path> <PartitionCode> <size> --start-sector <n>"
#   "<type> part format <path> <number> <VolumeName>"
# Values below are the GPT default System partition (sheet PartitionTypes: C12A7328-..., 209715200
# bytes, Emu68Boot) and the MBR default boot partition (0xB, 36700160 bytes minimum).

$ErrorActionPreference = 'Stop'
$exe = Join-Path $HstFolder 'hst.imager.exe'
New-Item -ItemType Directory -Force $WorkFolder | Out-Null

function Invoke-ImagerScript([string]$Name, [string[]]$Lines) {
    $script = Join-Path $WorkFolder "$Name.txt"
    [IO.File]::WriteAllLines($script, $Lines, (New-Object Text.UTF8Encoding $false))
    "=== $Name"
    $Lines | ForEach-Object { "  > $_" }
    # hst.imager writes its errors to stderr; keep going so every case is shown.
    $ErrorActionPreference = 'Continue'
    $out = & $exe script $script 2>&1 | ForEach-Object { "$_" }
    $ErrorActionPreference = 'Stop'
    $out | Where-Object { $_ -match 'ERR|CMD|Error|error|Done|Required|Unrecognized|Cannot' } | ForEach-Object { "  $_" }
    "  exit code: $LASTEXITCODE"
}

$gpt = Join-Path $WorkFolder 'gpt.img'
$mbr = Join-Path $WorkFolder 'mbr.img'
Remove-Item $gpt, $mbr -ErrorAction SilentlyContinue

Invoke-ImagerScript 'gpt' @(
    "blank `"$gpt`" 314572800"
    "gpt init `"$gpt`""
    "gpt part add `"$gpt`" C12A7328-F81F-11D2-BA4B-00A0C93EC93B 209715200 --start-sector 2048"
    "gpt part format `"$gpt`" 1 Emu68Boot"
)

Invoke-ImagerScript 'mbr' @(
    "blank `"$mbr`" 314572800"
    "mbr init `"$mbr`""
    "mbr part add `"$mbr`" 0xB 36700160 --start-sector 2048"
    "mbr part format `"$mbr`" 1 Emu68Boot"
)

Invoke-ImagerScript 'gpt-info' @("gpt info `"$gpt`"")
Invoke-ImagerScript 'mbr-info' @("mbr info `"$mbr`"")
