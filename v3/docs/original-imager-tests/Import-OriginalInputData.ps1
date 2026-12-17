# Shared by the package test scripts: loads the current imager's input data functions and fills
# $Script:InputCSVs from a saved copy of the spreadsheet, as Get-InputFiles does from the
# internet. Dot-source it with $Repo and $Sheet set.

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
foreach ($line in (Get-Content $Sheet -Encoding UTF8)) {
    if ($null -eq $target -and -not $line.StartsWith('#START_')) { continue }   # the snapshot's own notes
    if ($line.StartsWith('#START_')) {
        # The full sheet has genetVersions and GENETVersions. Get-InputFiles fails to add the second
        # name (names ignore case) and carries on, adding its rows to the first; so does this.
        $tableName = $line.Substring(7).Trim()
        if (-not $Script:InputCSVs.psobject.Properties[$tableName]) {
            $Script:InputCSVs | Add-Member -MemberType NoteProperty -Name $tableName -Value ([pscustomobject]@{ Headers = $null; Rows = New-Object System.Collections.Generic.List[String[]] })
        }
        $target = $Script:InputCSVs.$tableName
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
