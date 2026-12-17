param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # The folder with the downloaded packages.
    [Parameter(Mandatory)][string]$Downloads
)
# For the default choices (Emu68 Release, Kickstart 3.2.3, Roadshow demo), runs the current imager's
# own Get-PackagestoInstall and Get-PackageDownloadList, then hands each download that isn't a
# .lha, .zip, .lzx or .card to Write-PackageInstallLines, as Write-ImageCreation and
# Invoke-SequentialFileOperation do, and shows whether it comes back.
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Get-PackageDownloadList', 'Write-PackageInstallLines', 'Join-PathMulti') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
function Write-ErrorMessage { param($Message) "  error message: $Message" | Out-Host }

$Script:Settings = [pscustomobject]@{ Version = [version]'2.3'; WebPackagesDownloadLocation = $Downloads }
$Script:GUIActions = [pscustomobject]@{
    KickstartVersiontoUse = '3.2.3'; Emu68VersionType = 'Release'; InstallOSFiles = $true; NetworkStack = 'Roadshow - Demo'
    EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = 'MBR'
    SelectedIconSet = ''; Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
}
$Script:GUICurrentStatus = [pscustomobject]@{ AvailablePackagesNeedingGeneration = 'TRUE'; ListofPackageFilestoInstall = @{} }
Get-SelectablePackages
$valid = Get-PackagestoInstall
$downloadList = Get-PackageDownloadList -ValidPackages $valid

"downloads in the list: $(@($downloadList).Count)"
foreach ($d in $downloadList) {
    if ([IO.Path]::GetExtension($d.OutputLocation) -in '.lha', '.zip', '.lzx', '.card') { continue }
    "$($d.PackageName): $($d.SourceLocation) ($($d.SourceType))"
    $marker = Join-Path ([IO.Path]::GetTempPath()) "returned-$([guid]::NewGuid())"
    # Run in a child so the imager's "exit" can be seen.
    powershell.exe -NoProfile -Command "
        function Write-InformationMessage { param(`$Message) }
        function Write-ErrorMessage { param(`$Message) Write-Host `"  error message: `$Message`" }
        . '$((Get-ChildItem $fn -Recurse -Filter 'Write-PackageInstallLines.ps1').FullName)'
        Write-PackageInstallLines -SourceLocationToProcess '$($d.OutputLocation)' -SourceType '$($d.SourceType)'
        New-Item -ItemType File '$marker' | Out-Null
    "
    if (Test-Path $marker) { "  came back"; Remove-Item $marker } else { "  did not come back (exit)" }
}
