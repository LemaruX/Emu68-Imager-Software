param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # The folder with the downloaded package archives.
    [Parameter(Mandatory)][string]$Downloads,
    # Where to write rows.txt, files.txt, overwritten.txt and icons.txt.
    [Parameter(Mandatory)][string]$OutFolder,
    [string]$Kickstart = '3.2.3',
    [string]$IconSet = 'GlowIcons',
    [string[]]$Languages = @('English', 'Deutsch', 'Français')
)
# Installs every PackagestoInstall row (for one Kickstart, icon set and languages) whose archive is
# in $Downloads or is one of the imager's own local archives, with the current imager's own
# Write-PackageInstallLines, into a temporary folder. Then lists what it wrote, for v3's installer
# to be compared with:
#   rows.txt         the rows installed, in the fixture format of New-PackageFileFixtures.ps1
#   files.txt        every file written: Drive\Path;SHA-256
#   overwritten.txt  every file written more than once, in order
#   icons.txt        the icons kept to be changed later (ModifyInfoFile): DestinationPath;SourcePath
#   missing.txt      where files would have gone that aren't in their archive
# config.txt and cmdline.txt are left out: they hold the time they were made, and v3's boot file
# tests compare them separately. Files the user supplies (UserFiles) are left out, and so are
# downloads that aren't .lha, .zip, .lzx or .card, which stop the current imager (issue 19).
# Downloads are installed in row order, then the local archives, as in the one-at-a-time mode.
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Write-PackageInstallLines', 'Export-TextFile', 'Copy-BytestoFile', 'Add-InstallDirectory',
               'Get-ZipObject', 'Get-LhaObject', 'Get-LzxObject', 'Join-PathMulti', 'Update-Emu68ImagerDocumentation') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
foreach ($f in 'ZipDecryptor', 'LHAEngine', 'UNLZX', 'AmigaIcons') { . (Join-Path $Repo "Assets\Functions\CSharp\$f.ps1") }
$overwritten = [System.Collections.Generic.List[string]]::new()
function Write-WarningMessage { param($Message) if ($Message -match '^(.*) already exists!') { $overwritten.Add($Matches[1]) } }

$root = Join-Path ([IO.Path]::GetTempPath()) "install-$([guid]::NewGuid())"
$local = Join-Path $Repo 'Assets\AmigaFiles\LocalAmigaPackages'
$Script:Settings = [pscustomobject]@{ Version = [version]'2.3'; InterimAmigaDrives = $root; WebPackagesDownloadLocation = $Downloads }
$Script:GUIActions = [pscustomobject]@{
    KickstartVersiontoUse = $Kickstart; Emu68VersionType = 'Release'; SelectedIconSet = $IconSet
    Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
}
foreach ($l in $Languages) { $Script:GUIActions.Languages.Add($l) }

$skippedTypes = 'Local - Files - Config.txt', 'Local - Files - Cmdline.txt', 'UserFiles - Local - Files', 'UserFiles - Local - Archive'
$lists = [System.Collections.Generic.Dictionary[string, System.Collections.Generic.List[psobject]]]::new([StringComparer]::OrdinalIgnoreCase)
$order = [System.Collections.Generic.List[string]]::new()
$localOrder = [System.Collections.Generic.List[string]]::new()
$rows = foreach ($row in (Get-InputFileCSV -CSV 'PackagestoInstall')) {
    if ($row.SourceType -in $skippedTypes -or -not $row.SourceLocation) { continue }
    # Other files stop the current imager (issue 19).
    if ([IO.Path]::GetExtension($row.SourceLocation) -notin '.lha', '.zip', '.lzx', '.card') { continue }
    $isLocal = $row.SourceType -eq 'Local - Archive'
    $path = Join-Path $(if ($isLocal) { $local } else { $Downloads }) $row.SourceLocation
    if (-not (Test-Path -LiteralPath $path)) { continue }
    if (-not $lists.ContainsKey($path)) {
        $lists[$path] = [System.Collections.Generic.List[psobject]]::new()
        if ($isLocal) { $localOrder.Add($path) } else { $order.Add($path) }
    }
    $lists[$path].Add($row)
    $row
}
New-Item -ItemType Directory -Force $OutFolder | Out-Null
$rows | ForEach-Object {
    ($_.PackageName, $_.SourceType, $_.SourceLocation, $_.SourcePath, $_.ArchiveinArchiveName,
     $_.DrivetoInstall, $_.DestinationPath, $_.ModifyInfoFile) -join ';'
} | Set-Content -Encoding UTF8 (Join-Path $OutFolder 'rows.txt')

$Script:GUICurrentStatus = [pscustomobject]@{
    ListofPackageFilestoInstall = $lists
    FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    CreatedDirectoriesonImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    AmigaIconstoModify = [System.Collections.Generic.List[psobject]]::new()
}
$prefix = "\\?\$root\"
function Get-Relative($p) { $p.Replace($prefix, '').Replace("$root\", '') }

# A file that isn't in its archive leaves no bytes: the imager shows an error and carries on.
# Record those instead of writing an empty file.
$missing = [System.Collections.Generic.List[string]]::new()
$copyBytes = ${function:Copy-BytestoFile}
function Copy-BytestoFile { param($Bytes, $DestinationPath)
    if ($null -eq $Bytes) { $missing.Add((Get-Relative $DestinationPath)); return }
    & $copyBytes -Bytes $Bytes -DestinationPath $DestinationPath
}
function Write-ErrorMessage { param($Message) [Console]::WriteLine("ERROR: $Message") }
$ErrorActionPreference = 'SilentlyContinue'
foreach ($path in @($order) + @($localOrder)) {
    Write-PackageInstallLines -SourceLocationToProcess $path -SourceType $lists[$path][0].SourceType
}
$ErrorActionPreference = 'Stop'
$missing | Set-Content -Encoding UTF8 (Join-Path $OutFolder 'missing.txt')
$sha = [Security.Cryptography.SHA256]::Create()
Get-ChildItem -LiteralPath $root -Recurse -File | ForEach-Object {
    "$($_.FullName.Substring($root.Length + 1));$([BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($_.FullName))).Replace('-', ''))"
} | Sort-Object | Set-Content -Encoding UTF8 (Join-Path $OutFolder 'files.txt')
$overwritten | ForEach-Object { Get-Relative $_ } | Set-Content -Encoding UTF8 (Join-Path $OutFolder 'overwritten.txt')
$Script:GUICurrentStatus.AmigaIconstoModify | ForEach-Object { "$(Get-Relative $_.DestinationPath);$($_.SourcePath)" } |
    Set-Content -Encoding UTF8 (Join-Path $OutFolder 'icons.txt')
"rows: $(@($rows).Count), archives: $($order.Count + $localOrder.Count), files: $(@(Get-ChildItem -LiteralPath $root -Recurse -File).Count), overwritten: $($overwritten.Count), icons: $($Script:GUICurrentStatus.AmigaIconstoModify.Count)"
Remove-Item -LiteralPath $root -Recurse -Force
