param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # A folder with install media (ADFs, CD images, archives) to look through.
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][string]$Out
)
# Runs the current imager's own Get-OSSources and Compare-ADFHashes (or Compare-CDHashes for 3.9)
# for a few setups, and writes what is needed and what was found, for v3's InstallMediaFinder to
# be compared with:
#   <case>|needed|Name|SourceType|FriendlyName|ArchiveinArchiveName|ArchiveinArchivePassword
#   <case>|found|Name|FriendlyName|file name|Hash|InstallMedia|Source        (found ones only)
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Compare-CDHashes', 'Compare-ADFHashes', 'Get-OSSources') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
. (Join-Path $Repo 'Assets\Functions\CSharp\ISOExtractor.ps1')
function Show-WarningorError { }

$cases = @(
    @{ Name = 'ws31'; Ks = '3.1'; Icons = 'Standard'; Languages = @('English'); Disk = 'MBR' }
    @{ Name = 'ws32'; Ks = '3.2'; Icons = 'Standard'; Languages = @('English'); Disk = 'MBR' }
    @{ Name = 'ws32-glow-de'; Ks = '3.2'; Icons = 'GlowIcons'; Languages = @('English', 'German'); Disk = 'GPT' }
    @{ Name = 'ws3221-glow'; Ks = '3.2.2.1'; Icons = 'GlowIcons'; Languages = @('English'); Disk = 'MBR' }
    @{ Name = 'ws323-glow-cz-uk'; Ks = '3.2.3'; Icons = 'GlowIcons'; Languages = @('English', 'Czech', 'EnglishUK'); Disk = 'MBR' }
    @{ Name = 'ws39'; Ks = '3.9'; Icons = 'Standard'; Languages = @('English'); Disk = 'MBR' }
)
$result = foreach ($case in $cases) {
    $Script:GUIActions = [pscustomobject]@{
        KickstartVersiontoUse = $case.Ks; Emu68VersionType = 'Release'; InstallOSFiles = $true; NetworkStack = 'Roadshow - Demo'
        EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = $case.Disk
        SelectedIconSet = $case.Icons; Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
    }
    foreach ($l in $case.Languages) { $Script:GUIActions.Languages.Add($l) }
    $Script:GUICurrentStatus = [pscustomobject]@{ AvailablePackagesNeedingGeneration = 'TRUE' }
    foreach ($n in Get-OSSources) {
        "$($case.Name)|needed|$($n.SourceLocation)|$($n.SourceType)|$($n.InstallMediaFriendlyName)|$($n.ArchiveinArchiveName)|$($n.ArchiveinArchivePassword)"
    }
    $found = if ($case.Ks -eq '3.9') { Compare-CDHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }
             else { Compare-ADFHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }
    foreach ($m in $found | Where-Object IsMatched) {
        "$($case.Name)|found|$($m.ADF_Name)|$($m.FriendlyName)|$(Split-Path $m.Path -Leaf)|$($m.Hash)|$($m.InstallMedia)|$($m.Source)"
    }
}
$result | Set-Content -Encoding UTF8 $Out
"$(@($result).Count) lines"
