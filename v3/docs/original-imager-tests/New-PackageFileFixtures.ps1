param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (v3 keeps one in
    # %LOCALAPPDATA%\Emu68 Imager\input-data.tsv); the snapshot doesn't have PackagestoInstall.
    [Parameter(Mandatory)][string]$Sheet,
    # Where to write the trimmed table and the expected lists.
    [Parameter(Mandatory)][string]$OutFolder
)
# Makes the files v3's package file tests compare against. Writes package-files-sheet.txt (the
# PackagestoInstall rows of a few packages) and, per case, the rows the current imager's own
# Get-InputFileCSV "PackagestoInstall" keeps for those packages, with the user's drive and folder
# changes applied. Each case starts from a fresh copy of the tables (see issue 16).
# Output lines: PackageName;SourceType;SourceLocation;SourcePath;ArchiveinArchiveName;
# DrivetoInstall;DestinationPath;ModifyInfoFile, in table order.
# Run with Windows PowerShell 5.1.

# The package names as the Packages table spells them; PackagestoInstall spells some differently.
$packages = 'AHI 4.18', 'AmigaAmp', 'AuxFiles', 'DirectoryOpus', 'HippoPlayer', 'WHDLoadWrapper', 'xSysInfo'

$cases = @(
    @{ Name = 'files-ws323-glowicons-moved'; Ks = '3.2.3'; Icons = 'GlowIcons'; Languages = 'English', 'Danish', 'German'
       Moves = @{ AmigaAmp = @('System', 'Music\AmigaAMP'); DirectoryOpus = @('Work', 'Programs\DOpus'); HippoPlayer = @('Work', 'Hippo') } }
    @{ Name = 'files-ws31-standard'; Ks = '3.1'; Icons = 'Standard'; Languages = @('English'); Moves = @{} }
)

New-Item -ItemType Directory -Force $OutFolder | Out-Null

# The trimmed table.
$lines = Get-Content $Sheet -Encoding UTF8
$start = [array]::IndexOf($lines, '#START_PackagestoInstall')
$header = $lines[$start + 1]
$nameColumn = [array]::IndexOf($header.Split(';'), 'PackageName')
$rows = for ($i = $start + 2; $i -lt $lines.Count -and -not $lines[$i].StartsWith('#START_'); $i++) {
    if ($lines[$i].Split(';')[$nameColumn] -in $packages) { $lines[$i] }
}
@('#START_PackagestoInstall', $header) + $rows | Set-Content -Encoding UTF8 (Join-Path $OutFolder 'package-files-sheet.txt')
"wrote package-files-sheet.txt ($($rows.Count) rows)"

foreach ($case in $cases) {
    . (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
    $Script:GUIActions = [pscustomobject]@{
        KickstartVersiontoUse = $case.Ks; Emu68VersionType = 'Release'; InstallOSFiles = $true; NetworkStack = ''
        EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = 'MBR'
        SelectedIconSet = $case.Icons; Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
    }
    foreach ($l in $case.Languages) { $Script:GUIActions.Languages.Add($l) }
    $Script:GUICurrentStatus = [pscustomobject]@{ AvailablePackagesNeedingGeneration = 'TRUE' }
    Get-SelectablePackages
    foreach ($row in $Script:GUIActions.AvailablePackages.Rows) {
        if ($case.Moves.ContainsKey($row.PackageName)) {
            $row.PackageUserDrive, $row.PackageUserPath = $case.Moves[$row.PackageName]
        }
    }

    (Get-InputFileCSV -CSV 'PackagestoInstall').Where({ $_.PackageName -in $packages }) | ForEach-Object {
        ($_.PackageName, $_.SourceType, $_.SourceLocation, $_.SourcePath, $_.ArchiveinArchiveName,
         $_.DrivetoInstall, $_.DestinationPath, $_.ModifyInfoFile) -join ';'
    } | Set-Content -Encoding UTF8 (Join-Path $OutFolder "$($case.Name).txt")
    "wrote $($case.Name)"
}
