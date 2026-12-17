param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # Where to write the expected files.
    [Parameter(Mandatory)][string]$OutFolder
)
# Makes the files v3's Wi-Fi settings tests compare against, with the current imager's own
# Write-WirelessPrefs (and the functions it calls), written into a temporary folder.
# Output: <case>.wireless.prefs. Cases must match WirelessPrefsTests.cs.

$ErrorActionPreference = 'Stop'
function Write-InformationMessage { param($Message) }
function Write-WarningMessage { param($Message) }
$fn = Join-Path $Repo 'Assets\Functions'
foreach ($name in 'Join-PathMulti', 'Write-WirelessPrefs', 'Get-WirelessPrefs', 'Export-TextFile') {
    . (Get-ChildItem $fn -Recurse -Filter "$name.ps1" | Select-Object -First 1).FullName
}

$cases = @(
    @{ Name = 'plain'; Ssid = 'MyNetwork'; Password = 'password123' }
    # Spaces, quotes, a semicolon, a backslash, an accented letter and letters outside Latin-1.
    @{ Name = 'awkward'; Ssid = " Caf$([char]0xE9) `"5G`" "; Password = "a;b\c `"d`" $([char]0x0142) $([char]0x0436) $([char]0x20AC)" }
)

New-Item -ItemType Directory -Force $OutFolder | Out-Null
foreach ($case in $cases) {
    $drives = Join-Path ([IO.Path]::GetTempPath()) "wireless-$([guid]::NewGuid())"
    New-Item -ItemType Directory -Force "$drives\System\Prefs\Env-Archive\Sys" | Out-Null
    $Script:Settings = [pscustomobject]@{ InterimAmigaDrives = $drives }
    $Script:GUICurrentStatus = [pscustomobject]@{ FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new() }
    $Script:GUIActions = [pscustomobject]@{ SSID = $case.Ssid; WifiPassword = $case.Password }

    Write-WirelessPrefs

    Copy-Item -LiteralPath "$drives\System\Prefs\Env-Archive\Sys\wireless.prefs" -Destination (Join-Path $OutFolder "$($case.Name).wireless.prefs")
    Remove-Item -LiteralPath $drives -Recurse -Force
    "wrote $($case.Name)"
}
