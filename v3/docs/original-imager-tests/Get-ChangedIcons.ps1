param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # A folder with the user's install media (ADFs, the OS 3.9 CD, Boing Bags).
    [Parameter(Mandatory)][string]$Folder,
    # SupportingFiles.zip, as downloaded by the imager.
    [Parameter(Mandatory)][string]$SupportingFiles,
    # The Workbench to install, as on the OS page; languages comma-separated.
    [Parameter(Mandatory)][string]$Kickstart,
    [Parameter(Mandatory)][string]$IconSet,
    [Parameter(Mandatory)][string]$Languages,
    # Where to list the changed icons: path;SHA-256;tool types.
    [Parameter(Mandatory)][string]$OutFile
)
# Installs Workbench with the imager's own Write-OSInstallLines (the fix suggested for issue 21
# applied), then changes the icons it kept with its own Update-Infofiles (the fix suggested for
# issue 22 applied, so "Modify" works), for the InfoFiles rows of "OS Install" and
# "Emu68 Imager Workbench Files", and lists the icons written.
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Compare-CDHashes', 'Compare-ADFHashes', 'Get-OSSources', 'Write-OSInstallLines', 'Update-Infofiles', 'Import-TextFile',
               'Get-ADFObject', 'Get-LhaObject', 'Get-ZipObject', 'Join-PathMulti', 'Add-InstallDirectory', 'Get-UAEFSDB', 'Update-UAEFSDB',
               'Get-BackdropPrefs', 'Copy-BytestoFile') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
foreach ($f in 'ISOExtractor', 'UnADF', 'LHAEngine', 'ZipDecryptor', 'AmigaIcons') { . (Join-Path $Repo "Assets\Functions\CSharp\$f.ps1") }
function Show-WarningorError { }
function Write-WarningMessage { param($Message) }
$ErrorActionPreference = 'Stop'

function Set-Fix($name, $old, $new, $issue) {
    $text = (Get-Command $name).Definition
    if (-not $text.Contains($old)) { throw "$name has changed; the issue $issue fix no longer applies." }
    Set-Item "Function:$name" $text.Replace($old, $new)
}
Set-Fix Write-OSInstallLines '$ListofFiles[$line.SourcePath]' '$ListofFiles[$line.SourcePath.Replace(''/'', ''\'')]' 21
Set-Fix Update-Infofiles 'Foreach ($IconLine in $icon.ToolTypes) {' 'Foreach ($IconLine in @($icon.ToolTypes)) {' 22
Set-Fix Update-Infofiles '$IconLine = ($HashTableforOldandNewToolTypes[$IconLine])' '$icon.ToolTypes[$icon.ToolTypes.IndexOf($IconLine)] = $HashTableforOldandNewToolTypes[$IconLine]' 22

$root = Join-Path ([IO.Path]::GetTempPath()) "changed-$([guid]::NewGuid())"
$Script:Settings = [pscustomobject]@{ Version = [version]'2.3'; InterimAmigaDrives = $root }
$Script:GUIActions = [pscustomobject]@{
    KickstartVersiontoUse = $Kickstart; Emu68VersionType = 'Release'; InstallOSFiles = $true; NetworkStack = 'Roadshow - Demo'
    EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = 'MBR'
    SelectedIconSet = $IconSet; Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
    WorkbenchBackDropEnabled = $true; FoundInstallMediatoUse = $null
}
foreach ($l in $Languages -split ',') { $Script:GUIActions.Languages.Add($l) }
$Script:GUICurrentStatus = [pscustomobject]@{
    AvailablePackagesNeedingGeneration = 'TRUE'; InstallMediaLookup = $null; ListofOSFilestoInstall = $null
    FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    CreatedDirectoriesonImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    AmigaScriptstoModify = [System.Collections.Generic.List[psobject]]::new()
    AmigaDefaultIcons = [System.Collections.Generic.List[psobject]]::new()
    AmigaIconstoModify = [System.Collections.Generic.List[psobject]]::new()
    ListofInfoFilestoChange = $null; SupportingFiles = Get-ZipObject -Path $SupportingFiles
}
$Script:GUIActions.FoundInstallMediatoUse = @(if ($Kickstart -eq '3.9') { Compare-CDHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }
    else { Compare-ADFHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }) | Where-Object IsMatched

# As Get-InstallRequirements.ps1 lines 10-34 and 100.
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
$Script:GUICurrentStatus.ListofInfoFilestoChange = @(Get-InputFileCSV 'InfoFiles').Where({ $_.PackageName -in 'OS Install', 'Emu68 Imager Workbench Files' })

Write-OSInstallLines
Update-Infofiles

$sha = [Security.Cryptography.SHA256]::Create()
$Script:GUICurrentStatus.AmigaIconstoModify | ForEach-Object {
    $bytes = [IO.File]::ReadAllBytes($_.DestinationPath)
    "$($_.DestinationPath.Substring("\\?\$root\".Length));$([BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', ''));$(([AmigaIconKit.AmigaIconEngine]::ReadIcon($bytes)).ToolTypes -join ' | ')"
} | Set-Content -Encoding UTF8 $OutFile
Remove-Item -LiteralPath $root -Recurse -Force
