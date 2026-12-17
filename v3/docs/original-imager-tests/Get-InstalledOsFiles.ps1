param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # A folder with the user's install media (ADFs, the OS 3.9 CD, Boing Bags).
    [Parameter(Mandatory)][string]$Folder,
    # Where to write a folder of results per setup.
    [Parameter(Mandatory)][string]$OutFolder
)
# Installs Workbench with the current imager's own Write-OSInstallLines for a few setups, after
# finding the media and building InstallMediaLookup as Get-InstallRequirements does, and lists:
#   rows.txt     the OSFilestoInstall rows in the order used, with the medium each comes from
#   files.txt    every file written (protection bits included, in _UAEFSDB.___): path;SHA-256
#   icons.txt    default icons:  D|SourceLocation|SourcePath|SHA-256 of the icon saved again
#                icons to change: M|destination|SourcePath|SHA-256 of the icon saved again
#   scripts.txt  scripts kept to be changed: ScriptSource|destination|SHA-256
#   error.txt    only if the imager's own run stopped (issue 21); the lists are then from a second
#                run with '/' changed to '\' in ADF source paths
# Run with Windows PowerShell 5.1.

. (Join-Path $PSScriptRoot 'Import-OriginalInputData.ps1')
foreach ($f in 'Compare-CDHashes', 'Compare-ADFHashes', 'Get-OSSources', 'Write-OSInstallLines', 'Get-ADFObject', 'Get-LhaObject',
               'Get-ZipObject', 'Join-PathMulti', 'Add-InstallDirectory', 'Get-UAEFSDB', 'Update-UAEFSDB', 'Get-BackdropPrefs', 'Copy-BytestoFile') {
    . (Get-ChildItem $fn -Recurse -Filter "$f.ps1" | Select-Object -First 1).FullName
}
foreach ($f in 'ISOExtractor', 'UnADF', 'LHAEngine', 'ZipDecryptor', 'AmigaIcons') { . (Join-Path $Repo "Assets\Functions\CSharp\$f.ps1") }
function Show-WarningorError { }
$sha = [Security.Cryptography.SHA256]::Create()
function Get-Hash($bytes) { [BitConverter]::ToString($sha.ComputeHash([byte[]]$bytes)).Replace('-', '') }

$cases = @(
    @{ Name = 'ws31'; Ks = '3.1'; Icons = 'Standard'; Languages = @('English'); Backdrop = $true }
    @{ Name = 'ws32'; Ks = '3.2'; Icons = 'Standard'; Languages = @('English'); Backdrop = $true }
    @{ Name = 'ws32-glow-de'; Ks = '3.2'; Icons = 'GlowIcons'; Languages = @('English', 'German'); Backdrop = $false }
    @{ Name = 'ws323-glow-cz'; Ks = '3.2.3'; Icons = 'GlowIcons'; Languages = @('English', 'Czech'); Backdrop = $true }
    @{ Name = 'ws39'; Ks = '3.9'; Icons = 'Standard'; Languages = @('English'); Backdrop = $true }
)
foreach ($case in $cases) {
    $out = Join-Path $OutFolder $case.Name
    New-Item -ItemType Directory -Force $out | Out-Null
    $root = Join-Path ([IO.Path]::GetTempPath()) "os-$([guid]::NewGuid())"
    $Script:Settings = [pscustomobject]@{ Version = [version]'2.3'; InterimAmigaDrives = $root }
    $Script:GUIActions = [pscustomobject]@{
        KickstartVersiontoUse = $case.Ks; Emu68VersionType = 'Release'; InstallOSFiles = $true; NetworkStack = 'Roadshow - Demo'
        EnableUSBStack = $false; PoseidonVersion = ''; MUIVersion = '3.8'; AHIVersion = ''; DiskType = 'MBR'
        SelectedIconSet = $case.Icons; Languages = [System.Collections.Generic.List[PSCustomObject]]::new(); AvailablePackages = New-PackageTable
        WorkbenchBackDropEnabled = $case.Backdrop; FoundInstallMediatoUse = $null
    }
    foreach ($l in $case.Languages) { $Script:GUIActions.Languages.Add($l) }
    $Script:GUICurrentStatus = [pscustomobject]@{
        AvailablePackagesNeedingGeneration = 'TRUE'; InstallMediaLookup = $null; ListofOSFilestoInstall = $null
        FilesInstalledOnImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        CreatedDirectoriesonImage = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        AmigaScriptstoModify = [System.Collections.Generic.List[psobject]]::new()
        AmigaDefaultIcons = [System.Collections.Generic.List[psobject]]::new()
        AmigaIconstoModify = [System.Collections.Generic.List[psobject]]::new()
    }
    $Script:GUIActions.FoundInstallMediatoUse = @(if ($case.Ks -eq '3.9') { Compare-CDHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }
        else { Compare-ADFHashes -MaximumFilestoCheck 500 -PathtoADFFiles $Folder }) | Where-Object IsMatched

    # As Get-InstallRequirements.ps1 lines 10-34.
    $SourceLocationHash = @{}
    (Get-InputFileCSV -CSV 'OSSources') | Group-Object SourceLocation | ForEach-Object {
        $_.Group | Sort-Object { if ([string]::IsNullOrWhiteSpace($_.ArchiveinArchiveName)) { 1 } else { 0 } } | Select-Object -First 1
    } | Select-Object SourceLocation, ArchiveinArchiveName, ArchiveinArchivePassword | ForEach-Object { $SourceLocationHash[$_.SourceLocation] = $_ }
    $Script:GUICurrentStatus.InstallMediaLookup = @{}
    $Script:GUIActions.FoundInstallMediatoUse | ForEach-Object {
        $match = $SourceLocationHash[$_.ADF_Name]
        $Script:GUICurrentStatus.InstallMediaLookup[$_.ADF_Name] = [PSCustomObject]@{
            InstallMedia = $_.InstallMedia; FileName = [IO.Path]::GetFileNameWithoutExtension($_.Path); FullPath = $_.Path
            ArchiveinArchiveName = if ($match) { $match.ArchiveinArchiveName } else { $null }
            ArchiveinArchivePassword = if ($match) { $match.ArchiveinArchivePassword } else { $null }
        }
    }
    $Script:GUICurrentStatus.ListofOSFilestoInstall = Get-InputFileCSV -CSV "OSFilestoInstall" | Sort-Object -Property SourceLocation

    $Script:GUICurrentStatus.ListofOSFilestoInstall | ForEach-Object {
        ($_.SourceLocation, $_.SourcePath, $_.DrivetoInstall, $_.DestinationPath, $_.DecompressFile, $_.ProtectionBits, $_.DefaultIcons,
         $_.ScriptModifyFile, $_.ModifyInfoFile, $_.OSPrefsFile, $_.FullPath, $_.InstallMedia, $_.ArchiveinArchiveName, $_.ArchiveinArchivePassword) -join '|'
    } | Set-Content -Encoding UTF8 (Join-Path $out 'rows.txt')

    # Main.ps1 sets $ErrorActionPreference = "Stop" and nothing catches errors around Write-OSInstallLines,
    # so an error here ends the real imager's run. It is written to error.txt; the run is then repeated with
    # '/' in SourcePath turned into '\' (rows with Update/Disk.info) so the rest can still be compared.
    $ErrorActionPreference = 'Stop'
    $errorFile = Join-Path $out 'error.txt'
    Remove-Item -LiteralPath $errorFile -ErrorAction SilentlyContinue
    try { Write-OSInstallLines }
    catch {
        "$($_.Exception.Message)`r`n$($_.InvocationInfo.PositionMessage)" | Set-Content -Encoding UTF8 $errorFile
        Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
        $Script:GUICurrentStatus.CreatedDirectoriesonImage.Clear()
        $Script:GUICurrentStatus.ListofOSFilestoInstall | Where-Object InstallMedia -eq 'Disk' | ForEach-Object { $_.SourcePath = $_.SourcePath.Replace('/', '\') }
        Write-OSInstallLines
    }
    $ErrorActionPreference = 'Continue'

    $prefix = "\\?\$root\"
    function Get-Relative($p) { if ($p) { $p.Replace($prefix, '') } else { '' } }
    Get-ChildItem -LiteralPath $root -Recurse -File | ForEach-Object {
        "$($_.FullName.Substring($root.Length + 1));$(Get-Hash ([IO.File]::ReadAllBytes($_.FullName)))"
    } | Sort-Object | Set-Content -Encoding UTF8 (Join-Path $out 'files.txt')
    @(
        $Script:GUICurrentStatus.AmigaDefaultIcons | ForEach-Object { "D|$($_.SourceLocation)|$($_.SourcePath)|$(Get-Hash ([AmigaIconKit.AmigaIconEngine]::ToBytes($_.IconData)))" }
        $Script:GUICurrentStatus.AmigaIconstoModify | ForEach-Object { "M|$(Get-Relative $_.DestinationPath)|$($_.SourcePath)|$(Get-Hash ([AmigaIconKit.AmigaIconEngine]::ToBytes($_.IconData)))" }
    ) | Set-Content -Encoding UTF8 (Join-Path $out 'icons.txt')
    $Script:GUICurrentStatus.AmigaScriptstoModify | ForEach-Object { "$($_.ScriptSource)|$(Get-Relative $_.DestinationPath)|$(Get-Hash $_.Bytes)" } |
        Set-Content -Encoding UTF8 (Join-Path $out 'scripts.txt')
    "$($case.Name): rows $(@($Script:GUICurrentStatus.ListofOSFilestoInstall).Count), files $(@(Get-ChildItem -LiteralPath $root -Recurse -File).Count), default icons $($Script:GUICurrentStatus.AmigaDefaultIcons.Count), icons to change $($Script:GUICurrentStatus.AmigaIconstoModify.Count), scripts $($Script:GUICurrentStatus.AmigaScriptstoModify.Count)"
    Remove-Item -LiteralPath $root -Recurse -Force
}
