param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # v3's input data snapshot.
    [Parameter(Mandatory)][string]$Snapshot
)
# Issue 15: an unticked package still gets its folders (FoldersToAdd), icon changes (InfoFiles),
# path changes (FileContentsModifyPath) and script changes (ScriptModify). Runs the current
# imager's Get-SelectablePackages and Get-PackagestoInstall, unticks AmigaAmp and Directory Opus
# on the Software page, then applies the same filters Get-InstallRequirements uses.
# Run with Windows PowerShell 5.1.

$Sheet = $Snapshot
. (Join-Path $PSScriptRoot "Import-OriginalInputData.ps1")

$Script:GUIActions = [pscustomobject]@{
    KickstartVersiontoUse = '3.2.3'; Emu68VersionType = 'Release'; InstallOSFiles = $true; NetworkStack = 'Roadshow - Demo'
    EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = 'MBR'; SelectedIconSet = ''
    Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
}
$Script:GUICurrentStatus = [pscustomobject]@{ AvailablePackagesNeedingGeneration = 'TRUE' }
Get-SelectablePackages
foreach ($row in $Script:GUIActions.AvailablePackages.Rows) {
    if ($row.PackageName -in 'AmigaAmp', 'DirectoryOpus') { $row.PackageNameUserSelected = $false }
}
$ValidPackages = Get-PackagestoInstall

foreach ($name in 'AmigaAmp', 'DirectoryOpus') { "$name selected: $($ValidPackages[$name].PackageSelected)" }
# The filters from Get-InstallRequirements.ps1, unchanged.
(Get-InputFileCSV -CSV "FolderstoAdd").where({ $ValidPackages[$_.PackageName] }) |
    Where-Object PackageName -in 'AmigaAmp', 'DirectoryOpus' | ForEach-Object { "FoldersToAdd: $($_.PackageName) -> $($_.DrivetoInstall):$($_.LocationtoInstall)" }
@(Get-InputFileCSV 'InfoFiles').Where({ $ValidPackages[$_.PackageName] }) |
    Where-Object PackageName -in 'AmigaAmp', 'DirectoryOpus' | ForEach-Object { "InfoFiles: $($_.PackageName)" }
