param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (v3 keeps one in
    # %LOCALAPPDATA%\Emu68 Imager\input-data.tsv); the snapshot doesn't have PackagestoInstall.
    [Parameter(Mandatory)][string]$Sheet
)
# What happens to a package's files and folders when the user changes its folder on the
# Software page. Uses the current imager's own Get-SelectablePackages and Get-InputFileCSV.
# Get-InputFileCSV "PackagestoInstall" runs when the Run options window opens (Confirm-UserFiles,
# for Picasso96, when a Picasso96 .lha is in the user files folder) and again when the image is
# written (Get-InstallRequirements). Issues 16 and 17.
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')

$Script:GUIActions = [pscustomobject]@{
    KickstartVersiontoUse = '3.2.3'; Emu68VersionType = 'Release'; InstallOSFiles = $true; NetworkStack = ''
    EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = 'MBR'; SelectedIconSet = 'GlowIcons'
    Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
}
$Script:GUIActions.Languages.Add('English')
$Script:GUICurrentStatus = [pscustomobject]@{ AvailablePackagesNeedingGeneration = 'TRUE' }
Get-SelectablePackages
$amp = $Script:GUIActions.AvailablePackages.Rows | Where-Object PackageName -eq 'AmigaAmp'

function Show-AmigaAmp($when) {
    $file = (Get-InputFileCSV -CSV 'PackagestoInstall').Where({ $_.PackageName -eq 'AmigaAmp' -and $_.SourcePath -like '*AmigaAMP.info' }) | Select-Object -First 1
    "${when}: AmigaAMP.info goes to $($file.DrivetoInstall):$($file.DestinationPath)"
}

$amp.PackageUserPath = 'Music\AmigaAMP'
Show-AmigaAmp "Folder changed to Music\AmigaAMP, first read"
$amp.PackageUserPath = 'Tools\AmigaAMP'
Show-AmigaAmp "Then changed to Tools\AmigaAMP, next read"
$amp.PackageUserPath = $amp.PackageDefaultPath
Show-AmigaAmp "Then changed back to Programs\AmigaAMP, next read"

$folders = (Get-InputFileCSV -CSV 'FolderstoAdd').Where({ $_.PackageName -eq 'AmigaAmp' })
$amp.PackageUserPath = 'Music\AmigaAMP'
$folders = (Get-InputFileCSV -CSV 'FolderstoAdd').Where({ $_.PackageName -eq 'AmigaAmp' })
foreach ($f in $folders) { "Folder changed to Music\AmigaAMP: FolderstoAdd still has $($f.DrivetoInstall):$($f.LocationtoInstall)" }
