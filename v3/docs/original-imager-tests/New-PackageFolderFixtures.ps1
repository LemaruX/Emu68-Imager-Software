param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # v3's input data snapshot.
    [Parameter(Mandatory)][string]$Snapshot,
    # Where to write the expected lists.
    [Parameter(Mandatory)][string]$OutFolder
)
# Makes the folder lists v3's tests compare against, by running the same steps as the current
# imager's Get-InstallRequirements: FolderstoAdd rows of the listed packages plus
# Get-NewInstallPathFolders, then Select-Object -Unique. Every offered package is ticked and
# none is moved, so issues 15 and 17 don't come into it. Output lines:
# DrivetoInstall;LocationtoInstall;CreateInfoFile, in the imager's order.
# Run with Windows PowerShell 5.1.

$Sheet = $Snapshot
. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
. (Get-ChildItem $fn -Recurse -Filter 'Get-NewInstallPathFolders.ps1' | Select-Object -First 1).FullName

$cases = @(
    @{ Name = 'folders-ws323-release'; Ks = '3.2.3'; Emu68 = 'Release'; Net = 'Roadshow - Demo'; Disk = 'MBR' }
    @{ Name = 'folders-ws31-wip-gpt'; Ks = '3.1'; Emu68 = 'WIP'; Net = 'AmiTCPNG'; Disk = 'GPT' }
)

New-Item -ItemType Directory -Force $OutFolder | Out-Null
foreach ($case in $cases) {
    $Script:GUIActions = [pscustomobject]@{
        KickstartVersiontoUse = $case.Ks; Emu68VersionType = $case.Emu68; InstallOSFiles = $true; NetworkStack = $case.Net
        EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = $case.Disk; SelectedIconSet = ''
        Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
    }
    $Script:GUICurrentStatus = [pscustomobject]@{ AvailablePackagesNeedingGeneration = 'TRUE' }
    Get-SelectablePackages
    foreach ($row in $Script:GUIActions.AvailablePackages.Rows) { if ($row.PackageinScope) { $row.PackageNameUserSelected = $true } }
    $ValidPackages = Get-PackagestoInstall

    # As in Get-InstallRequirements.ps1.
    @(
        (Get-InputFileCSV -CSV "FolderstoAdd").where({ $ValidPackages[$_.PackageName] })
        Get-NewInstallPathFolders
    ) | Select-Object DrivetoInstall, LocationtoInstall, CreateInfoFile -Unique |
        ForEach-Object { "$($_.DrivetoInstall);$($_.LocationtoInstall);$($_.CreateInfoFile)" } |
        Set-Content -Encoding UTF8 (Join-Path $OutFolder "$($case.Name).txt")
    "wrote $($case.Name)"
}
