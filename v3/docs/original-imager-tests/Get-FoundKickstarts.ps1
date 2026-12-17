param(
    # A checkout of the current imager (any version with Compare-KickstartHashes).
    [Parameter(Mandatory)][string]$Repo,
    # Empty scratch folder.
    [Parameter(Mandatory)][string]$WorkFolder
)
# Runs the current imager's Compare-KickstartHashes on made-up "ROMs" (files of a ROM's size) with
# a made-up ROMHashes table, the same cases as v3's KickstartTests. Each case prints what the
# Check button would leave in FoundKickstarttoUse and whether the run would be blocked (issue 29):
# the block is Check-ProcessingImage's "If (-not ($Script:GUIActions.FoundKickstarttoUse))".
#
# Result on 2026-12-17 (upstream Development 26c20a0; the three files involved in the search and the
# Check button are the same in the released version): the same ROMs as v3 in every case. With only
# a WHDLoad ROM, and with a main ROM for another Workbench, FoundKickstarttoUse holds one entry with
# no KickstartVersion, so the run is not blocked.

$ErrorActionPreference = 'Stop'
. (Join-Path $Repo 'Assets\Functions\Emu68Settings\Compare-KickstartHashes.ps1')
function Show-WarningorError { param($Msg_Header, $Msg_Body, [switch]$BoxTypeNone, [switch]$BoxTypeError, [switch]$BoxTypeWarning, [switch]$ButtonType_OK) }
function Get-InputFileCSV { param($CSV) $script:Table }

function New-Rom([byte]$Seed, [int]$Size = 524288) {
    $bytes = New-Object byte[] $Size
    for ($i = 0; $i -lt $Size; $i++) { $bytes[$i] = $Seed }
    , $bytes
}
$a1200 = New-Rom 1; $a600 = New-Rom 2; $a500 = New-Rom 3 262144; $encrypted = New-Rom 4 524299
function Get-Md5($bytes) { [BitConverter]::ToString([Security.Cryptography.MD5]::Create().ComputeHash($bytes)).Replace('-', '') }
$script:Table = ConvertFrom-Csv -Delimiter ';' -InputObject @(
    'KickstartVersion;IncludeorExclude;ExcludeMessage;Hash;FriendlyName;FAT32Name;WHDLoadName'
    "3.1,3.9;Include;;$(Get-Md5 $a1200);A1200 3.1;A1200.rom;kick40068.A1200"
    "3.1,3.9;Exclude;Encrypted:;$(Get-Md5 $encrypted);Encrypted 3.1;;"
    ";Include;;$(Get-Md5 $a600);A600 3.1;;kick40063.A600"
    ";Include;;$(Get-Md5 $a500);A500 1.3;;kick34005.A500")

function Test-Case([string]$Name, [string]$Version, [hashtable]$Files, [int]$Maximum = 500) {
    $folder = Join-Path $WorkFolder $Name
    New-Item -ItemType Directory -Force $folder | Out-Null
    foreach ($file in $Files.Keys) {
        $path = Join-Path $folder $file
        New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
        [IO.File]::WriteAllBytes($path, $Files[$file])
    }
    $Script:GUIActions = [PSCustomObject]@{ KickstartVersiontoUse = $Version; FoundKickstarttoUse = $null }
    $result = Compare-KickstartHashes -PathtoKickstartFiles $folder -MaximumFilestoCheck $Maximum
    $Script:GUIActions.FoundKickstarttoUse = @($result | Where-Object { $_.Status -ne 'Not Found' })
    "=== $Name (Workbench $Version)"
    # As WPF_StartPage_Rompath_Button_Check: an encrypted ROM found for this Workbench clears the list.
    if ($Script:GUIActions.FoundKickstarttoUse | Where-Object { $_.KickstartVersion -and $_.IncludeorExclude -eq 'Exclude' }) { $Script:GUIActions.FoundKickstarttoUse = $null }
    $result | ForEach-Object {
        $where = if ($_.KickstartPath) { $_.KickstartPath.Substring($folder.Length + 1) }
        "  $($_.Status): $($_.FriendlyName) | main=$($_.KickstartVersion) | whd=$($_.WHDLoadName) | $where"
    }
    "  run blocked for no Kickstart: $(-not ($Script:GUIActions.FoundKickstarttoUse))"
}

Test-Case 'below' '3.1' @{ 'one.bin' = $a500; 'sub\two.bin' = $a1200 }
Test-Case 'only-whdload' '3.1' @{ 'a600.rom' = $a600 }
Test-Case 'other-workbench' '3.2' @{ 'a1200.rom' = $a1200 }
Test-Case 'encrypted' '3.1' @{ 'enc.rom' = $encrypted }
Test-Case 'encrypted-and-good' '3.1' @{ 'enc.rom' = $encrypted; 'good.rom' = $a1200 }
Test-Case 'too-many-below' '3.1' @{ 'a.rom' = $a600; 'sub\b.rom' = $a1200 } 1
Test-Case 'too-many' '3.1' @{ 'a.rom' = $a600; 'c.rom' = $a500 } 1
