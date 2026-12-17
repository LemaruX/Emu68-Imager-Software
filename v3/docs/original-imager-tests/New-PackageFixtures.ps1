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

$ErrorActionPreference = 'Stop'
function Write-InformationMessage { param($Message) }
function Write-WarningMessage { param($Message) }
function Write-ErrorMessage { param($Message) throw $Message }

$fn = Join-Path $Repo 'Assets\Functions'
foreach ($name in 'Get-InputFileCSV', 'Get-ConfigurablePackages', 'Get-SelectablePackages', 'Get-PackagestoInstall') {
    . (Get-ChildItem $fn -Recurse -Filter "$name.ps1" | Select-Object -First 1).FullName
}

$Script:Settings = [pscustomobject]@{ Version = [version]'2.3' }

# The tables as Get-InputFiles stores them, read from the snapshot instead of the internet.
$Script:InputCSVs = [pscustomobject]@{}
$headers = $null
$target = $null
foreach ($line in (Get-Content $Snapshot -Encoding UTF8)) {
    if ($null -eq $target -and -not $line.StartsWith('#START_')) { continue }   # the snapshot's own notes
    if ($line.StartsWith('#START_')) {
        $target = [pscustomobject]@{ Headers = $null; Rows = New-Object System.Collections.Generic.List[String[]] }
        $Script:InputCSVs | Add-Member -MemberType NoteProperty -Name $line.Substring(7).Trim() -Value $target
        $headers = $null
    }
    elseif ($null -eq $headers) {
        $target.Headers = $line.Split(';').Trim() | Where-Object { $_ -ne '' }
        $headers = $target.Headers
        $minIdx = [array]::IndexOf($headers, 'MinimumInstallerVersion')
        $maxIdx = [array]::IndexOf($headers, 'InstallerVersionLessThan')
    }
    else {
        $data = $line.Split(';')
        $min = if ($minIdx -ge 0 -and [version]::TryParse($data[$minIdx].Trim(), [ref][version]$null)) { [version]$data[$minIdx].Trim() } else { [version]'0.0.0' }
        $max = if ($maxIdx -ge 0 -and [version]::TryParse($data[$maxIdx].Trim(), [ref][version]$null)) { [version]$data[$maxIdx].Trim() } else { [version]'99.9.9' }
        if ($Script:Settings.Version -ge $min -and $Script:Settings.Version -lt $max) { $target.Rows.Add($data) }
    }
}

function New-PackageTable {
    $t = New-Object System.Data.DataTable
    foreach ($c in @('PackageNameUserSelected:bool', 'PackageNameDefaultInstall:bool', 'PackageName', 'PackageType',
            'PackageNameFriendlyName', 'PackageNameGroup', 'PackageNameDescription', 'PackageURL', 'PackageAuthor',
            'UserDefinableInstallPath:bool', 'PackageDefaultDrive', 'PackageUserDrive', 'PackageDefaultPath',
            'PackageUserPath', 'PackageinScope:bool')) {
        $n, $type = $c.Split(':')
        [void]$t.Columns.Add((New-Object System.Data.DataColumn $n, $(if ($type) { [bool] } else { [string] })))
    }
    return ,$t   # the comma stops PowerShell turning the empty table into nothing
}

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
