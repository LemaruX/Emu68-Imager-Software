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
