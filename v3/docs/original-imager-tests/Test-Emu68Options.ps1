# Checks the option names the current imager writes against what Emu68 itself accepts.
# Downloads Emu68 1.0.7 and 1.1.0-beta.1 from GitHub (michalsc/Emu68) into the given folder.
#   1.0.7 reads options from cmdline.txt: the names are text inside the Emu68 kernel.
#   1.1 reads them from config.txt as dtparam=name: the names are in the overlay files (.dtbo).
# Run with Windows PowerShell 5.1: powershell -File Test-Emu68Options.ps1 -Folder <empty folder>
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
New-Item -ItemType Directory -Force $Folder | Out-Null

function Get-Release($Tag) {
    $zip = Join-Path $Folder "$Tag.zip"
    $dir = Join-Path $Folder $Tag
    if (-not (Test-Path $dir)) {
        Invoke-WebRequest "https://github.com/michalsc/Emu68/releases/download/$Tag/Emu68-pistorm.zip" -OutFile $zip -UseBasicParsing
        [IO.Compression.ZipFile]::ExtractToDirectory($zip, $dir)
    }
    $dir
}

function Get-Text([byte[]]$Bytes) { [Text.Encoding]::GetEncoding(28591).GetString($Bytes) }

function Get-Gunzipped($Path) {
    $in = [IO.File]::OpenRead($Path)
    $gz = New-Object IO.Compression.GZipStream($in, [IO.Compression.CompressionMode]::Decompress)
    $out = New-Object IO.MemoryStream
    $gz.CopyTo($out); $gz.Close()
    $out.ToArray()
}

# Overlay parameter names: the names under __overrides__ in a .dtbo are stored in its strings block.
function Get-OverlayParameters($Path) {
    $b = [IO.File]::ReadAllBytes($Path)
    $be = { param($o) ([int]$b[$o] -shl 24) -bor ([int]$b[$o+1] -shl 16) -bor ([int]$b[$o+2] -shl 8) -bor [int]$b[$o+3] }
    $structOff = & $be 8; $stringsOff = & $be 12
    $names = @(); $p = $structOff; $depth = 0; $inOverrides = $false; $overridesDepth = 0
    while ($true) {
        $token = & $be $p; $p += 4
        switch ($token) {
            1 { # begin node
                $start = $p; while ($b[$p] -ne 0) { $p++ }
                $name = [Text.Encoding]::ASCII.GetString($b, $start, $p - $start)
                $p = ($p + 4) -band -4; $depth++
                if ($name -eq '__overrides__') { $inOverrides = $true; $overridesDepth = $depth }
            }
            2 { if ($inOverrides -and $depth -eq $overridesDepth) { $inOverrides = $false }; $depth-- }
            3 { # property
                $len = & $be $p; $nameOff = & $be ($p + 4); $p += 8
                if ($inOverrides) {
                    $s = $stringsOff + $nameOff; $e = $s; while ($b[$e] -ne 0) { $e++ }
                    $names += [Text.Encoding]::ASCII.GetString($b, $s, $e - $s)
                }
                $p = ($p + $len + 3) -band -4
            }
            4 { }
            9 { return $names | Select-Object -Unique }
        }
    }
}

$r107 = Get-Release 'v1.0.7'
$b11 = Get-Release 'v1.1.0-beta.1'

"=== Emu68 1.0.7: names the imager writes to cmdline.txt (Get-CmdlineTxt.ps1)"
$k107 = Get-Text ([IO.File]::ReadAllBytes((Join-Path $r107 'Emu68-pistorm')))
foreach ($name in 'sd.unit0=', 'emmc.unit0=', 'buptest=', 'bupiter=', 'sd.low_speed', 'emmc.low_speed',
                  'unicam.boot', 'unicam.smooth', 'unicam.b=', 'unicam.c=', 'unicam.integer', 'scanline=') {
    "{0,-16} {1}" -f $name, $(if ($k107.Contains($name)) { 'found in Emu68' } else { 'NOT FOUND in Emu68' })
}
$ver = [regex]::Match($k107, '\$VER: unicam[^\x00]*').Value
"(Unicam driver inside 1.0.7: $ver)"

""
"=== Emu68 1.1.0-beta.1: dtparam names the imager writes to config.txt (Get-ConfigTXT.ps1)"
$overlays = Join-Path $b11 'overlays'
$checks = [ordered]@{
    'diagnostic' = 'buptest', 'bupsize', 'bupiter'
    'sdhc'       = 'unit0', 'dma', 'irq', 'low_speed', 'Speed'
    'emmc'       = 'unit0', 'dma', 'irq', 'low_speed', 'Speed'
    'unicam'     = 'boot', 'type', 'smooth', 'b', 'c', 'integer', 'sc', 'scl'
}
foreach ($overlay in $checks.Keys) {
    $accepted = Get-OverlayParameters (Join-Path $overlays "$overlay.dtbo")
    "dtoverlay=$overlay accepts: $($accepted -join ', ')"
    foreach ($name in $checks[$overlay]) {
        "  dtparam={0,-10} {1}" -f $name, $(if ($accepted -ccontains $name) { 'accepted' } else { 'NOT ACCEPTED' })
    }
}
$k11 = Get-Text (Get-Gunzipped (Join-Path $b11 'Emu68-pistorm.gz'))
$ver = [regex]::Match($k11, '\$VER: unicam[^\x00]*').Value
"(Unicam driver inside 1.1.0-beta.1: $ver)"
