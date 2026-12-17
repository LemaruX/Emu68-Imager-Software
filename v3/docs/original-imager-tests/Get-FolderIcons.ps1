param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # A folder with the user's install media (ADFs, the OS 3.9 CD, Boing Bags).
    [Parameter(Mandatory)][string]$Folder,
    # The Workbench to install: Kickstart version, icon set and languages, as on the OS page.
    [Parameter(Mandatory)][string]$Kickstart,
    [Parameter(Mandatory)][string]$IconSet,
    [Parameter(Mandatory)][string]$Languages,   # comma-separated, e.g. English,German
    # The disk layout and folders (lines T|MBR or GPT|screen height, F|subtype|volume for FAT32
    # partitions in disk order, A|volume|default|imported files folder|host for Amiga partitions in
    # the order Get-AllGUIPartitionBoundaries -Amiga gives, D|drive|folder|icon for FoldersToAdd).
    [Parameter(Mandatory)][string]$Spec,
    # Where to list what Write-FoldersandIcons made: path;SHA-256 per file, path\ per folder.
    [Parameter(Mandatory)][string]$OutFile
)
# Installs Workbench with the imager's own Write-OSInstallLines (for the default icons), then runs
# its Write-FoldersandIcons into empty drives and lists what that made. The partition lists are
# given here rather than read from the Disk Layout page, which needs the WPF window. The fix
# suggested for issue 21 is applied to Write-OSInstallLines, or 3.1 and 3.2 with Standard icons stop.
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Compare-CDHashes', 'Compare-ADFHashes', 'Get-OSSources', 'Write-OSInstallLines', 'Write-FoldersandIcons', 'Get-CombinedSystemDataFAT32Partitions', 'Add-InterimDriveFolders',
               'Get-ADFObject', 'Get-LhaObject', 'Get-ZipObject', 'Join-PathMulti', 'Add-InstallDirectory', 'Get-UAEFSDB', 'Update-UAEFSDB',
               'Get-BackdropPrefs', 'Copy-BytestoFile') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
foreach ($f in 'ISOExtractor', 'UnADF', 'LHAEngine', 'ZipDecryptor', 'AmigaIcons') { . (Join-Path $Repo "Assets\Functions\CSharp\$f.ps1") }
function Show-WarningorError { }
$ErrorActionPreference = 'Stop'

$lines = Get-Content -Encoding UTF8 $Spec | ForEach-Object { , ($_ -split '\|') }
$t = $lines | Where-Object { $_[0] -eq 'T' }

$osRoot = Join-Path ([IO.Path]::GetTempPath()) "os-$([guid]::NewGuid())"
$Script:Settings = [pscustomobject]@{ Version = [version]'2.3'; InterimAmigaDrives = $osRoot
    AmigaDiskIconXPosition = 15; AmigaDiskIconYPosition = 4; AmigaDiskIconYPositionSpacing = 5; AmigaDiskIconWidth = 64; AmigaDiskIconHeight = 64 }
$Script:GUIActions = [pscustomobject]@{
    KickstartVersiontoUse = $Kickstart; Emu68VersionType = 'Release'; InstallOSFiles = $true; NetworkStack = 'Roadshow - Demo'
    EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = $t[1]
    SelectedIconSet = $IconSet; Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
    WorkbenchBackDropEnabled = $true; FoundInstallMediatoUse = $null
    AvailableScreenModesWB = @([pscustomobject]@{ FriendlyName = 'Test'; Height = [int]$t[2] }); ScreenModetoUseWB = 'Test'
}
foreach ($l in $Languages -split ',') { $Script:GUIActions.Languages.Add($l) }
$Script:GUICurrentStatus = [pscustomobject]@{
    AvailablePackagesNeedingGeneration = 'TRUE'; InstallMediaLookup = $null; ListofOSFilestoInstall = $null
    FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    CreatedDirectoriesonImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    AmigaScriptstoModify = [System.Collections.Generic.List[psobject]]::new()
    AmigaDefaultIcons = [System.Collections.Generic.List[psobject]]::new()
    AmigaIconstoModify = [System.Collections.Generic.List[psobject]]::new()
    AmigaPartitionsandBoundaries = $null; GPTMBRPartitionsandBoundaries = $null; FolderstoAdd = $null
}
$Script:GUIActions.FoundInstallMediatoUse = @(if ($Kickstart -eq '3.9') { Compare-CDHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }
    else { Compare-ADFHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }) | Where-Object IsMatched

# As Get-InstallRequirements.ps1 lines 10-34.
$SourceLocationHash = @{}
(Get-InputFileCSV -CSV 'OSSources') | Group-Object SourceLocation | ForEach-Object {
    $_.Group | Sort-Object { if ([string]::IsNullOrWhiteSpace($_.ArchiveinArchiveName)) { 1 } else { 0 } } | Select-Object -First 1
} | Select-Object SourceLocation, ArchiveinArchiveName, ArchiveinArchivePassword | ForEach-Object { $SourceLocationHash[$_.SourceLocation] = $_ }
$Script:GUICurrentStatus.InstallMediaLookup = @{}
$Script:GUIActions.FoundInstallMediatoUse | ForEach-Object {
    $match = $SourceLocationHash[$_.ADF_Name]
    $Script:GUICurrentStatus.InstallMediaLookup[$_.ADF_Name] = [PSCustomObject]@{
        InstallMedia = $_.InstallMedia; FileName = [IO.Path]::GetFileNameWithoutExtension($_.Path); FullPath = $_.Path
        ArchiveinArchiveName = if ($match) { $match.ArchiveinArchiveName } else { $null }
        ArchiveinArchivePassword = if ($match) { $match.ArchiveinArchivePassword } else { $null }
    }
}
$Script:GUICurrentStatus.ListofOSFilestoInstall = Get-InputFileCSV -CSV "OSFilestoInstall" | Sort-Object -Property SourceLocation
# The fix suggested for issue 21, so 3.1 and 3.2 with Standard icons get through.
$fixed = (Get-Command Write-OSInstallLines).Definition.Replace('$ListofFiles[$line.SourcePath]', '$ListofFiles[$line.SourcePath.Replace(''/'', ''\'')]')
if ($fixed -eq (Get-Command Write-OSInstallLines).Definition) { throw 'Write-OSInstallLines has changed; the issue 21 fix no longer applies.' }
Set-Item Function:Write-OSInstallLines $fixed
Write-OSInstallLines
Remove-Item -LiteralPath $osRoot -Recurse -Force

# The partitions and folders, as the Disk Layout page and Get-InstallRequirements would give them.
$Script:GUICurrentStatus.GPTMBRPartitionsandBoundaries = @($lines | Where-Object { $_[0] -eq 'F' } | ForEach-Object {
    [pscustomobject]@{ Partition = [pscustomobject]@{ PartitionType = $t[1]; PartitionSubType = $_[1]; VolumeName = $_[2] } } })
$Script:GUICurrentStatus.AmigaPartitionsandBoundaries = @($lines | Where-Object { $_[0] -eq 'A' } | ForEach-Object {
    [pscustomobject]@{ Partition = [pscustomobject]@{ VolumeName = $_[1]; DefaultAmigaWorkbenchPartition = $_[2] -eq 'True'; ImportedFilesPath = $_[3] } } })
$Script:GUICurrentStatus.FolderstoAdd = @($lines | Where-Object { $_[0] -eq 'D' } | ForEach-Object {
    [pscustomobject]@{ DrivetoInstall = $_[1]; LocationtoInstall = $_[2]; CreateInfoFile = $_[3] -eq 'True' } })

$root = Join-Path ([IO.Path]::GetTempPath()) "icons-$([guid]::NewGuid())"
$Script:Settings.InterimAmigaDrives = $root
$Script:GUICurrentStatus.CreatedDirectoriesonImage.Clear()
Add-InterimDriveFolders   # as Write-ImageCreation does before installing
Write-FoldersandIcons

$sha = [Security.Cryptography.SHA256]::Create()
@(
    Get-ChildItem -LiteralPath $root -Recurse -File | ForEach-Object {
        "$($_.FullName.Substring($root.Length + 1));$([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($_.FullName))).Replace('-', ''))" }
    Get-ChildItem -LiteralPath $root -Recurse -Directory | ForEach-Object { "$($_.FullName.Substring($root.Length + 1))\" }
) | Sort-Object | Set-Content -Encoding UTF8 $OutFile
Remove-Item -LiteralPath $root -Recurse -Force
