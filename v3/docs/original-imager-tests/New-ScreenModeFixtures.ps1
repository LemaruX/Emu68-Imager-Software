param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # v3's input data snapshot (for the ScreenModesWB and P96Resolutions rows).
    [Parameter(Mandatory)][string]$Snapshot,
    # Where to write the expected files.
    [Parameter(Mandatory)][string]$OutFolder
)
# Makes the files v3's screen mode tests compare against, by running the current imager's own
# Write-ScreenModes (and the functions it calls) into a temporary folder for a few fixed sets of
# choices. Output per case: <case>.<file name the imager wrote>.

$ErrorActionPreference = 'Stop'
function Write-InformationMessage { param($Message) }
function Write-WarningMessage { param($Message) }
function Write-ErrorMessage { param($Message) throw $Message }

$fn = Join-Path $Repo 'Assets\Functions'
foreach ($name in 'Join-PathMulti', 'Write-ScreenModes', 'Get-P96Settings', 'Export-P96Settings', 'Get-ScreenModePrefs',
    'Confirm-WBScreenModeRequirements', 'Export-TextFile', 'Copy-BytestoFile', 'P96Objects', 'New-P96Resolution',
    'New-P96Mode', 'Get-P96Timings') {
    . (Get-ChildItem $fn -Recurse -Filter "$name.ps1" | Select-Object -First 1).FullName
}

# A table as Get-InputFileCSV gives it: Include TRUE, for imager 2.3, sheet order.
$lines = Get-Content $Snapshot -Encoding UTF8
function Get-InputFileCSV {
    param($CSV)
    $start = [array]::IndexOf($lines, "#START_$CSV")
    $header = $lines[$start + 1].Split(';')
    for ($i = $start + 2; $i -lt $lines.Count -and -not $lines[$i].StartsWith('#START_'); $i++) {
        $f = $lines[$i].Split(';')
        if ($f[0] -ne 'TRUE') { continue }
        if ([version]'2.3' -lt [version]$f[1] -or [version]'2.3' -ge [version]$f[2]) { continue }
        $o = [ordered]@{}; for ($c = 0; $c -lt $header.Count; $c++) { $o[$header[$c]] = $f[$c] }
        [pscustomobject]$o
    }
}

$custom = 'RTG:1920x1080', 'RTG:1024x768', '1234x768', 'RTG:320x200'
$cases = @(
    @{ Name = 'rtg-720p'; Type = 'RTG'; Mode = 'VideoCore:1280x720 32bit BGRA (1280*720)'; Depth = 24; Full = $false; P96 = $null }
    @{ Name = 'rtg-full'; Type = 'RTG'; Mode = 'VideoCore:1920x1080 32bit BGRA (1920*1080)'; Depth = 24; Full = $true; P96 = $custom }
    @{ Name = 'native-ocs'; Type = 'Native'; Mode = 'PAL:High Res. (640*256)'; Depth = 3; Full = $false; P96 = $custom }
    @{ Name = 'native-ecs'; Type = 'Native'; Mode = 'PAL:High Res. (640*256)'; Depth = 4; Full = $false; P96 = $custom }
    @{ Name = 'native-aga'; Type = 'Native'; Mode = 'PAL:High Res. (640*256)'; Depth = 8; Full = $false; P96 = $custom }
    @{ Name = 'native-ecsmode'; Type = 'Native'; Mode = 'DBLNTSC:High Res. No Flicker (640*400)'; Depth = 2; Full = $false; P96 = $custom }
)

New-Item -ItemType Directory -Force $OutFolder | Out-Null
foreach ($case in $cases) {
    $drives = Join-Path ([IO.Path]::GetTempPath()) "screenmodes-$([guid]::NewGuid())"
    New-Item -ItemType Directory -Force "$drives\System\Devs", "$drives\System\Prefs\Env-Archive\Sys" | Out-Null

    $Script:Settings = [pscustomobject]@{ Version = [version]'2.3'; InterimAmigaDrives = $drives }
    $Script:GUICurrentStatus = [pscustomobject]@{
        FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new()
        Picasso96UserFiles    = $case.Full
    }
    $Script:GUIActions = [pscustomobject]@{
        ScreenModeType           = $case.Type
        ScreenModetoUseWB        = $case.Mode
        ScreenModeWBColourDepth  = [double]$case.Depth      # the slider's value
        AvailableScreenModesWB   = @(Get-InputFileCSV -CSV 'ScreenModesWB')
        SelectedP96Resolutions   = if ($case.P96) { @($case.P96 | ForEach-Object { [pscustomobject]@{ Value = $_ } }) }
    }

    Write-ScreenModes

    Get-ChildItem $drives -Recurse -File | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $OutFolder "$($case.Name).$($_.Name)")
    }
    Remove-Item -LiteralPath $drives -Recurse -Force
    "wrote $($case.Name)"
}
