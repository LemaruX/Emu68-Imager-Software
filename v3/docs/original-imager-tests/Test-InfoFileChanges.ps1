param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # A folder with the user's Workbench 3.1 ADFs (HDToolbox.info is taken from Install3_1).
    [Parameter(Mandatory)][string]$Folder,
    # SupportingFiles.zip, as downloaded by the imager.
    [Parameter(Mandatory)][string]$SupportingFiles,
    # Where DirectoryOpus is moved to, drive:folder (e.g. Work:Programs\DOpus or System:Apps\DOpus).
    [string]$MoveTo = 'Work:Programs\DOpus'
)
# Runs the imager's own Update-Infofiles on the HDToolbox icon from the Workbench 3.1 Install disk:
#   1. as HDToolBoxPi3.info and HDToolBoxPi4.info, whose InfoFiles rows say "Modify" (change
#      SCSI_DEVICE_NAME=scsi.device): prints the tool types before and after;
#   2. as DirectoryOpus.info with DirectoryOpus moved (-MoveTo): to another drive, or within System.
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Update-Infofiles', 'Compare-ADFHashes', 'Get-OSSources', 'Get-ADFObject', 'Get-ZipObject', 'Join-PathMulti', 'Import-TextFile') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
foreach ($f in 'UnADF', 'ZipDecryptor', 'AmigaIcons') { . (Join-Path $Repo "Assets\Functions\CSharp\$f.ps1") }
function Write-WarningMessage { param($Message) }
function Show-WarningorError { }
$ErrorActionPreference = 'Stop'   # as Main.ps1

$root = Join-Path ([IO.Path]::GetTempPath()) "infofiles-$([guid]::NewGuid())"
$Script:Settings = [pscustomobject]@{ Version = [version]'2.3'; InterimAmigaDrives = $root }
$Script:GUIActions = [pscustomobject]@{ KickstartVersiontoUse = '3.1'; Emu68VersionType = 'Release'; InstallOSFiles = $true; SelectedIconSet = 'Standard'
    Languages = [System.Collections.Generic.List[PSCustomObject]]::new() }
$Script:GUICurrentStatus = [pscustomobject]@{
    FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    AmigaIconstoModify = [System.Collections.Generic.List[psobject]]::new()
    ListofInfoFilestoChange = $null
    SupportingFiles = Get-ZipObject -Path $SupportingFiles
}
# Get-InstallRequirements line 100, with the packages these rows belong to selected.
$Script:GUICurrentStatus.ListofInfoFilestoChange = @(Get-InputFileCSV 'InfoFiles').Where({ $_.PackageName -in 'OS Install', 'DirectoryOpus' })

$install = Compare-ADFHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder | Where-Object { $_.IsMatched -and $_.ADF_Name -eq 'Install3_1' } | Select-Object -First 1
if (-not $install) { throw "No Workbench 3.1 Install disk in $Folder." }
$adf = Get-ADFObject -Path $install.Path
$entry = $adf.GetAllEntries($false) | Where-Object { $_.RelativeWindowsPathUnSanitised -eq 'HDTools\HDToolbox.info' }
$bytes = $adf.ReadFileContentByPath($entry.AmigaPath)

function Add-Icon($drive, $path) {
    $destination = Join-PathMulti $root $drive $path -UseFullPath -ExtendedPrefix
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
    $Script:GUICurrentStatus.AmigaIconstoModify.Add([pscustomobject]@{
        IconData = [AmigaIconKit.AmigaIconEngine]::ReadIcon($bytes); SourceLocation = 'Install3_1'; SourcePath = 'HDTools\HDToolbox.info'; DestinationPath = $destination })
    $destination
}

"HDToolbox.info from $($install.ADF_Name), tool types: $(([AmigaIconKit.AmigaIconEngine]::ReadIcon($bytes)).ToolTypes -join ' | ')"
$pi3 = Add-Icon 'System' 'Tools\HDToolBoxPi3.info'
$pi4 = Add-Icon 'System' 'Tools\HDToolBoxPi4.info'
Update-Infofiles
foreach ($p in $pi3, $pi4) {
    "After Update-Infofiles, $([IO.Path]::GetFileName($p)): $(([AmigaIconKit.AmigaIconEngine]::ReadIcon([IO.File]::ReadAllBytes($p))).ToolTypes -join ' | ')"
}

# DirectoryOpus moved, as on the packages page: the imager's own Get-InputFileCSV moves its
# PackagestoInstall and InfoFiles rows, and the icon goes where the moved PackagestoInstall row says.
# One move per run: Get-InputFileCSV changes its cached rows, so a second move is ignored (issue 16).
foreach ($move in @(, ($MoveTo -split ':', 2))) {
    $Script:GUIActions | Add-Member -Force AvailablePackages (New-PackageTable)
    $row = $Script:GUIActions.AvailablePackages.NewRow()
    $row.PackageName = 'DirectoryOpus'; $row.UserDefinableInstallPath = $true; $row.PackageNameUserSelected = $true
    $row.PackageDefaultDrive = 'System'; $row.PackageDefaultPath = 'Programs\DOpus'; $row.PackageUserDrive = $move[0]; $row.PackageUserPath = $move[1]
    $Script:GUIActions.AvailablePackages.Rows.Add($row)
    $Script:GUICurrentStatus.ListofInfoFilestoChange = @(Get-InputFileCSV 'InfoFiles').Where({ $_.PackageName -eq 'DirectoryOpus' })
    $icon = @(Get-InputFileCSV 'PackagestoInstall').Where({ $_.PackageName -eq 'DirectoryOpus' -and $_.DestinationPath -like '*DirectoryOpus.info' })[0]
    $Script:GUICurrentStatus.AmigaIconstoModify.Clear()
    $null = Add-Icon $icon.DrivetoInstall $icon.DestinationPath
    $where = "$($move[0]):$($move[1]) (icon $($icon.DrivetoInstall)\$($icon.DestinationPath))"
    try { Update-Infofiles; "DirectoryOpus moved to ${where}: no error" }
    catch { "DirectoryOpus moved to ${where}: $($_.Exception.Message)`r`n$($_.InvocationInfo.PositionMessage)" }
}
Remove-Item -LiteralPath $root -Recurse -Force
