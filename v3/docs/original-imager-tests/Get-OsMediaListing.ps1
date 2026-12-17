param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A saved copy of the whole input data spreadsheet (%LOCALAPPDATA%\Emu68 Imager\input-data.tsv).
    [Parameter(Mandatory)][string]$Sheet,
    # The install media to list: .adf and .iso files.
    [Parameter(Mandatory)][string[]]$Media,
    [Parameter(Mandatory)][string]$Out
)
# Lists the install media with the current imager's own readers (UnADF, ISOExtractor,
# UnixCompressZ and AmigaIconKit), for v3's copies to be compared with. One line per file:
#   media|path|AmigaPath|sanitised path|protection|size|comment|SHA-256|SHA-256 decompressed (.Z)|SHA-256 of the icon read and saved again (.info)
# For a CD, the files asked for are every SourcePath in OSFilestoInstall; a CD line has only
# media|path|SHA-256|…. Hashes are cut to 16 characters.
# Run with Windows PowerShell 5.1.

$ErrorActionPreference = 'Stop'
foreach ($f in 'UnADF', 'ISOExtractor', 'ZipDecryptor', 'AmigaIcons') { . (Join-Path $Repo "Assets\Functions\CSharp\$f.ps1") }
$sha = [Security.Cryptography.SHA256]::Create()
function Get-Hash($bytes) { if ($null -eq $bytes) { return 'NULL' } ([BitConverter]::ToString($sha.ComputeHash([byte[]]$bytes)).Replace('-', '')).Substring(0, 16) }
function Get-Extras($name, $bytes) {
    $z = if ($name -like '*.Z') { try { Get-Hash ([PowerShellZip.UnixCompressZ]::Decompress($bytes)) } catch { "FAILED $($_.Exception.InnerException.GetType().Name)" } } else { '' }
    $i = if ($name -like '*.info') { try { Get-Hash ([AmigaIconKit.AmigaIconEngine]::ToBytes([AmigaIconKit.AmigaIconEngine]::ReadIcon([byte[]]$bytes))) } catch { "FAILED $($_.Exception.InnerException.GetType().Name)" } } else { '' }
    "$z|$i"
}

# The CD paths: OSFilestoInstall's SourcePath column.
$lines = Get-Content $Sheet -Encoding UTF8
$start = [array]::IndexOf($lines, '#START_OSFilestoInstall')
$column = [array]::IndexOf($lines[$start + 1].Split(';'), 'SourcePath')
$cdPaths = @(for ($i = $start + 2; $i -lt $lines.Count -and -not $lines[$i].StartsWith('#START_'); $i++) { $lines[$i].Split(';')[$column] }) |
    Where-Object { $_ } | Sort-Object -Unique

$result = foreach ($path in $Media) {
    $name = Split-Path $path -Leaf
    if ($path -like '*.iso') {
        $batch = [ISOExtractor]::GetBatch($path, [string[]]$cdPaths)
        foreach ($item in $batch.Items) { "$name|$($item.Path)|$(Get-Hash $item.Bytes)|$(Get-Extras $item.Path $item.Bytes)" }
        continue
    }
    $adf = New-Object AmigaAdf.UnAdfEngine
    $adf.Load($path, '_')
    foreach ($e in $adf.GetAllEntries($false)) {
        $bytes = $adf.ReadFileContentByPath($e.AmigaPath)
        "$name|$($e.RelativeWindowsPathUnSanitised)|$($e.AmigaPath)|$($e.RelativeWindowsPath)|$($e.ProtectionString)|$($e.Size)|$($e.Comment)|$(Get-Hash $bytes)|$(Get-Extras $e.Name $bytes)"
    }
}
$result | Set-Content -Encoding UTF8 $Out
"$(@($result).Count) lines"
