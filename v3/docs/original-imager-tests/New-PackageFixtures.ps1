param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # v3's input data snapshot.
    [Parameter(Mandatory)][string]$Snapshot,
    # Where to write the expected lists.
    [Parameter(Mandatory)][string]$OutFolder
)
# Makes the lists v3's package tests compare against, by running the current imager's own
# Get-SelectablePackages and Get-PackagestoInstall (with its Get-InputFileCSV and
# Get-ConfigurablePackages) for a few fixed sets of choices. Each output line is
# "<PackageName>;<PackageType>;<PackageSelected>", sorted by name.
# Run with Windows PowerShell 5.1, as the current imager is.

$Sheet = $Snapshot
. (Join-Path $PSScriptRoot "Import-OriginalInputData.ps1")

# Ticked / Unticked: packages the user changed on the Software page.
$cases = @(
    @{ Name = 'release-roadshow'; Ks = '3.2.3'; Emu68 = 'Release'; Os = $true; Net = 'Roadshow - Demo'; Usb = $false; Poseidon = ''
       Mui = '3.8'; Ahi = ''; Disk = 'MBR'; P96 = $false; Roadshow = $false; Miami = $false; Ticked = @(); Unticked = @() }
    @{ Name = 'wip-everything'; Ks = '3.2.3'; Emu68 = 'WIP'; Os = $true; Net = 'lwip-amiga'; Usb = $true; Poseidon = '4.x'
       Mui = '5.0'; Ahi = '6.0'; Disk = 'GPT'; P96 = $true; Roadshow = $false; Miami = $false
       Ticked = @('AmigaAmp', 'HippoPlayer'); Unticked = @('Amelinium') }
    @{ Name = 'ws31-miami-full'; Ks = '3.1'; Emu68 = 'Release'; Os = $true; Net = 'Miami - Demo'; Usb = $false; Poseidon = ''
       Mui = '3.8'; Ahi = '4.18'; Disk = 'MBR'; P96 = $true; Roadshow = $false; Miami = $true; Ticked = @(); Unticked = @() }
    @{ Name = 'ws32-roadshow-full'; Ks = '3.2'; Emu68 = 'Release'; Os = $true; Net = 'Roadshow - Demo'; Usb = $false; Poseidon = ''
       Mui = '3.8'; Ahi = ''; Disk = 'MBR'; P96 = $false; Roadshow = $true; Miami = $false; Ticked = @(); Unticked = @() }
    @{ Name = 'ws39-no-network-poseidon-without-usb'; Ks = '3.9'; Emu68 = 'WIP'; Os = $true; Net = ''; Usb = $false; Poseidon = '6.x'
       Mui = '3.8'; Ahi = ''; Disk = 'MBR'; P96 = $false; Roadshow = $false; Miami = $false; Ticked = @(); Unticked = @() }
    @{ Name = 'emu68-only'; Ks = '3.2.3'; Emu68 = 'WIP'; Os = $false; Net = 'Roadshow - Demo'; Usb = $true; Poseidon = '4.x'
       Mui = '3.8'; Ahi = '6.0'; Disk = 'GPT'; P96 = $false; Roadshow = $false; Miami = $false; Ticked = @(); Unticked = @() }
)

New-Item -ItemType Directory -Force $OutFolder | Out-Null
foreach ($case in $cases) {
    $Script:GUIActions = [pscustomobject]@{
        KickstartVersiontoUse = $case.Ks
        Emu68VersionType      = $case.Emu68
        InstallOSFiles        = $case.Os
        NetworkStack          = $case.Net
        EnableUSBStack        = $case.Usb
        PoseidonVersion       = $case.Poseidon
        MUIVersion            = $case.Mui
        AHIVersion            = $case.Ahi
        DiskType              = $case.Disk
        SelectedIconSet       = ''
        Languages             = [System.Collections.Generic.List[PSCustomObject]]::new()
        AvailablePackages     = New-PackageTable
    }
    $Script:GUICurrentStatus = [pscustomobject]@{
        AvailablePackagesNeedingGeneration = 'TRUE'
        Picasso96UserFiles = if ($case.P96) { 'Picasso96 files' } else { $null }
        RoadshowUserFiles  = if ($case.Roadshow) { 'Roadshow files' } else { $null }
        MiamiUserFiles     = if ($case.Miami) { 'Miami files' } else { $null }
    }

    Get-SelectablePackages
    foreach ($row in $Script:GUIActions.AvailablePackages.Rows) {
        if ($row.PackageName -in $case.Ticked) { $row.PackageNameUserSelected = $true }
        if ($row.PackageName -in $case.Unticked) { $row.PackageNameUserSelected = $false }
    }

    $status = if ($case.Os) { Get-PackagestoInstall } else { Get-PackagestoInstall -Emu68Only }
    $status.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name);$($_.Value.PackageType);$($_.Value.PackageSelected)" } |
        Set-Content -Encoding UTF8 (Join-Path $OutFolder "$($case.Name).txt")
    "wrote $($case.Name)"
}
