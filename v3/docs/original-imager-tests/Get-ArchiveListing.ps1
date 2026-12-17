param(
    # The current imager's repository.
    [Parameter(Mandatory)][string]$Repo,
    # A folder of downloaded package archives.
    [Parameter(Mandatory)][string]$Folder,
    # The listing to write.
    [Parameter(Mandatory)][string]$Out
)
# Lists every entry of every .lha, .lzx and .zip in a folder with the current imager's own readers
# (Assets/Functions/CSharp), one line per entry: archive|name|cleaned name|...|first 16 hex digits
# of the SHA-256 of its bytes. v3 runs copies of the same readers (src/Emu68Imager.Core/Archives/
# Original); to check them, make the same listing with those copies and compare the two files.
# On 2026-12-17 all 102 package archives in the input data gave identical listings (7510 entries).
# Run with Windows PowerShell 5.1.
$ErrorActionPreference = 'Stop'
foreach ($f in 'LHAEngine.ps1', 'UNLZX.ps1', 'ZipDecryptor.ps1') { . (Join-Path $Repo "Assets\Functions\CSharp\$f") }
$sha = [System.Security.Cryptography.SHA256]::Create()
function Hash($b) { ([BitConverter]::ToString($sha.ComputeHash([byte[]]$b)) -replace '-', '').Substring(0, 16) }

$lines = New-Object System.Collections.Generic.List[string]
$files = Get-ChildItem -LiteralPath $Folder -File | Sort-Object { $_.Name.ToLowerInvariant() }
foreach ($file in $files) {
    $name = $file.Name
    try {
        switch ($file.Extension.ToLowerInvariant()) {
            '.lha' {
                $lha = [AmigaLha.LhaEngine]::OpenArchive($file.FullName, '_', $false)
                foreach ($e in $lha.Entries) {
                    $h = if ($e.IsDirectory) { '' } else { Hash $e.ReadAllBytes() }
                    $lines.Add("$name|$($e.OriginalPath)|$($e.CleansedPath)|$($e.IsDirectory)|$h")
                }
            }
            '.lzx' {
                $lzx = [AmigaLzx.LzxEngine]::Open($file.FullName, '_')
                foreach ($e in $lzx.Entries) { $lines.Add("$name|$($e.OriginalName)|$($e.SanitizedPath)|$(Hash $lzx.ExtractBytes($e))") }
            }
            '.zip' {
                $zip = [PowerShellZip.ZipDecryptor]::Open($file.FullName, $null)
                foreach ($e in $zip.Entries) {
                    $h = if ($e.Name.EndsWith('/')) { '' } else { Hash $e.GetBytes() }
                    $lines.Add("$name|$($e.Name)|$h")
                }
            }
        }
    }
    catch { $lines.Add("$name|FAILED $($_.Exception.GetType().Name): $($_.Exception.Message)") }
}
[IO.File]::WriteAllLines($Out, $lines, (New-Object System.Text.UTF8Encoding $false))
"$($lines.Count) entries"
