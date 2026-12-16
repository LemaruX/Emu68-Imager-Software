param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # Folder holding the SupportingFiles templates cmdline.txt, config11.txt and configlegacy.txt.
    [Parameter(Mandatory)][string]$Templates,
    # v3's input data snapshot (for the ScreenModes rows).
    [Parameter(Mandatory)][string]$Snapshot,
    # Where to write the expected files.
    [Parameter(Mandatory)][string]$OutFolder
)
# Makes the files v3's boot file tests compare against, with the current imager's own
# Get-ConfigTXT, Get-CmdlineTXT, CVT helpers and Export-TextFile, for a few fixed sets of
# settings. The version is 2.3 and the date 2026-12-16 12:00:00, so the files don't change.
# Output: <case>.config.txt and <case>.config.nobuptest.txt, <case>.cmdline.txt and
# <case>.cmdline.nobuptest.txt (what Get-* returns with and without -NoBuptest).

$ErrorActionPreference = 'Stop'
function Write-InformationMessage { param($Message) }
function Write-WarningMessage { param($Message) }
function Get-Date { [datetime]'2026-12-16T12:00:00' }
$fn = Join-Path $Repo 'Assets\Functions'
foreach ($name in 'Get-CmdlineTxt', 'Get-ConfigTXT', 'Get-CVTAspectRatio', 'get-cvtblanking', 'get-cvtInterlace', 'get-cvtmargins', 'Export-TextFile') {
    . (Get-ChildItem $fn -Recurse -Filter "$name.ps1" | Select-Object -First 1).FullName
}

$Script:Settings = [pscustomobject]@{ Version = [version]'2.3' }
$Script:GUICurrentStatus = [pscustomobject]@{ FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new() }

# The ScreenModes rows as Get-InputFileCSV gives them: Include TRUE, for imager 2.3, sheet order.
$lines = Get-Content $Snapshot -Encoding UTF8
$start = [array]::IndexOf($lines, '#START_ScreenModes')
$header = $lines[$start + 1].Split(';')
$modes = for ($i = $start + 2; $i -lt $lines.Count -and -not $lines[$i].StartsWith('#START_'); $i++) {
    $f = $lines[$i].Split(';')
    if ($f[0] -ne 'TRUE') { continue }
    if ([version]'2.3' -lt [version]$f[1] -or [version]'2.3' -ge [version]$f[2]) { continue }
    $o = [ordered]@{}; for ($c = 0; $c -lt $header.Count; $c++) { $o[$header[$c]] = $f[$c] }
    [pscustomobject]$o
}

function Read-Template([string]$name) { ([System.Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes((Join-Path $Templates $name)))).split("`n") }

$cases = @(
    @{ Name = 'release-unicam'; Config = 'configlegacy.txt'; Rom = 'A1200.47.111.rom'; Custom = $null
       Actions = @{ InstallOSFiles = $true; KickstartVersiontoUse = [version]'3.2.2.1'; SDLowSpeed = $true
           UnicamEnabled = $true; UnicamStartonBoot = $true; UnicamScalingType = 'Smooth'; UnicamBParameter = 250; UnicamCParameter = 375
           UnicamScanLinesNonLaced = 2; UnicamScanLinesLaced = 3; UnicamDeviceType = 'ft'
           SCSIDeviceDisabled = $false; AgnusType = 'PAL'; DMAEnabled = $false; IRQEnabled = $false; SDOverClockSpeed = ''
           ScreenModetoUse = '1920*1080-60' } }
    @{ Name = 'wip-custom'; Config = 'config11.txt'; Rom = 'A1200.47.111.rom'; Custom = $null
       Actions = @{ InstallOSFiles = $true; KickstartVersiontoUse = [version]'3.2.2.1'; SDLowSpeed = $false
           UnicamEnabled = $true; UnicamStartonBoot = $false; UnicamScalingType = 'Integer'; UnicamBParameter = 0; UnicamCParameter = 0
           UnicamScanLinesNonLaced = ''; UnicamScanLinesLaced = ''; UnicamDeviceType = 'c790'
           SCSIDeviceDisabled = $true; AgnusType = 'NTSC'; DMAEnabled = $true; IRQEnabled = $true; SDOverClockSpeed = '100'
           ScreenModetoUse = 'Custom'; CustomScreenMode_Width = 1280; CustomScreenMode_Height = 1024; CustomScreenMode_Framerate = 75
           CustomScreenMode_Aspect = '5:4'; CustomScreenMode_Margins = 'Enabled'; CustomScreenMode_Interlace = 'Progressive'; CustomScreenMode_RB = 'Reduced' } }
    @{ Name = 'wip-plain'; Config = 'config11.txt'; Rom = 'A1200.47.111.rom'; Custom = 'Kickstarts/Custom.rom'
       Actions = @{ InstallOSFiles = $false; KickstartVersiontoUse = [version]'3.1'; SDLowSpeed = $false
           UnicamEnabled = $false; UnicamStartonBoot = $false; UnicamScalingType = ''; UnicamBParameter = 0; UnicamCParameter = 0
           UnicamScanLinesNonLaced = ''; UnicamScanLinesLaced = ''; UnicamDeviceType = ''
           SCSIDeviceDisabled = $false; AgnusType = 'PAL'; DMAEnabled = $false; IRQEnabled = $false; SDOverClockSpeed = ''
           ScreenModetoUse = 'Auto' } }
)

New-Item -ItemType Directory -Force $OutFolder | Out-Null
foreach ($case in $cases) {
    $Script:GUIActions = [pscustomobject]($case.Actions + @{ AvailableScreenModes = $modes })
    $config = Read-Template $case.Config
    $cmdline = Read-Template 'cmdline.txt'
    $out = Join-Path $OutFolder $case.Name
    Export-TextFile -PC -AddLineFeeds -ExportFile "$out.config.txt" `
        -DatatoExport (Get-ConfigTXT -ConfigTxt $config -KickstartRomPath $case.Rom -CustomKickstartRomPath $case.Custom)
    Export-TextFile -PC -AddLineFeeds -ExportFile "$out.config.nobuptest.txt" `
        -DatatoExport (Get-ConfigTXT -ConfigTxt $config -NoBuptest -KickstartRomPath $case.Rom -CustomKickstartRomPath $case.Custom)
    Export-TextFile -PC -AddLineFeeds -ExportFile "$out.cmdline.txt" -DatatoExport (Get-CmdlineTXT -CmdlineTxt $cmdline)
    Export-TextFile -PC -AddLineFeeds -ExportFile "$out.cmdline.nobuptest.txt" -DatatoExport (Get-CmdlineTXT -CmdlineTxt $cmdline -NoBuptest)
    "wrote $($case.Name)"
}
