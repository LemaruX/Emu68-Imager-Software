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
    # The packages ticked, comma-separated. "OS Install" and "Emu68 Imager Workbench Files" are added.
    [Parameter(Mandatory)][string]$Packages,
    # Where IBrowse is put on the Software page (drive:folder).
    [string]$IBrowseAt = 'System:Programs\IBrowse',
    # A folder for copies of the scripts written (emptied first).
    [Parameter(Mandatory)][string]$OutFolder
)
# Installs Workbench with the imager's own Write-OSInstallLines (the fix suggested for issue 21
# applied), then changes the scripts it kept with its own Write-UpdatedAmigaScripts, for the
# ScriptModify and FileContentsModifyPath rows of the packages (listed as Get-InstallRequirements.ps1
# lines 89 and 91 do), and copies every script written to OutFolder.
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Compare-CDHashes', 'Compare-ADFHashes', 'Get-OSSources', 'Write-OSInstallLines', 'Write-UpdatedAmigaScripts', 'Get-ModifyFilePathScript', 'Export-TextFile',
               'Import-TextFile',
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

$root = Join-Path ([IO.Path]::GetTempPath()) "scripts-$([guid]::NewGuid())"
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
    ListofScriptstoChange = $null; ListofScriptstoModifyFilePath = $null; SupportingFiles = Get-ZipObject -Path $SupportingFiles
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

# The Software page: IBrowse where -IBrowseAt says (Get-InputFileCSV gives FileContentsModifyPath
# rows every package's drive and folder from this table).
$move = $IBrowseAt -split ':', 2
# The table was filled from the input data by the media check (Get-OSSources).
$row = @($Script:GUIActions.AvailablePackages.Rows).Where({ $_.PackageName -eq 'Ibrowse' })[0]
$row.PackageUserDrive = $move[0]; $row.PackageUserPath = $move[1]

# As Get-InstallRequirements.ps1 lines 89 and 91, with only the ticked packages (see issue 15).
$valid = @($Packages -split ',') + 'OS Install', 'Emu68 Imager Workbench Files'
$Script:GUICurrentStatus.ListofScriptstoChange = (Get-InputFileCSV -CSV "ScriptModify").where({ $_.PackageName -in $valid }) | Sort-Object -Property InstallOrder
$Script:GUICurrentStatus.ListofScriptstoModifyFilePath = @(Get-InputFileCSV -CSV "FileContentsModifyPath").where({ $_.PackageName -in $valid })

Write-OSInstallLines
# The package files would have made this folder (for IBrowse's script).
$null = New-Item -ItemType Directory -Force "$root\System\S\OneTimeRun"
Write-UpdatedAmigaScripts

if (Test-Path -LiteralPath $OutFolder) { Remove-Item -LiteralPath $OutFolder -Recurse -Force }
$names = @($Script:GUICurrentStatus.ListofScriptstoChange.ModifyScript) + @($Script:GUICurrentStatus.ListofScriptstoModifyFilePath.DestinationPath) | Sort-Object -Unique
foreach ($name in $names) {
    $to = Join-Path $OutFolder $name
    $null = New-Item -ItemType Directory -Force (Split-Path $to)
    Copy-Item -LiteralPath "\\?\$root\System\$name" $to
}
Remove-Item -LiteralPath $root -Recurse -Force
