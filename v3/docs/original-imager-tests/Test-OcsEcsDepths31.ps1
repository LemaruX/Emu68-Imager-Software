param(
    # A WinUAE config for a 3.1 machine (it is copied, never changed).
    [Parameter(Mandatory)][string]$Config,
    # An unencrypted Kickstart 3.1 ROM (the amiga-os-310-*.rom Amiga Forever files are encrypted).
    [Parameter(Mandatory)][string]$Rom,
    # The 3.1 Workbench folder, for C:SetPatch and DEVS:Monitors/PAL (only copied).
    [Parameter(Mandatory)][string]$Workbench,
    # depthtest built from depthtest.c (in this folder) for 68000.
    [Parameter(Mandatory)][string]$DepthTest,
    # Empty scratch folder.
    [Parameter(Mandatory)][string]$WorkFolder,
    [string]$WinUae = 'C:\Program Files\WinUAE\winuae64.exe'
)
# Opens screens at depths 1 to 8 in each PAL screen mode on Kickstart 3.1, once with the ECS
# chipset and once with OCS, and writes what opened. Boots a small scratch folder (SetPatch, the
# PAL monitor, depthtest) from a copy of the config, so the Workbench install isn't touched.
#
# Result on 2026-12-16 (WinUAE, Kickstart 3.1 40.063):
#   ECS: lores 5, lores lace 5, hires 4, hires lace 4, SuperHires 2
#   OCS: lores 5, lores lace 5, hires 4, hires lace 4, SuperHires not available

$ids = '00021000 00021004 00029000 00029004 00029020'
foreach ($run in 'ecs', 'ocs') {
    $boot = Join-Path $WorkFolder "boot31-$run"
    New-Item -ItemType Directory -Force "$boot\C", "$boot\S", "$boot\Devs\Monitors" | Out-Null
    Copy-Item "$Workbench\C\SetPatch" "$boot\C\"
    Copy-Item "$Workbench\Devs\Monitors\PAL" "$boot\Devs\Monitors\"
    Copy-Item $DepthTest "$boot\C\depthtest"
    [IO.File]::WriteAllText("$boot\S\Startup-Sequence",
        "C:SetPatch QUIET`nDEVS:Monitors/PAL`nC:depthtest $ids >SYS:result.txt`nEcho >SYS:done.txt done`n",
        [Text.Encoding]::ASCII)
    Remove-Item "$boot\result.txt", "$boot\done.txt" -ErrorAction SilentlyContinue

    $lines = Get-Content $Config | Where-Object { $_ -notmatch '^(win32\.serial_port|filesystem2|uaehf\d|use_gui|kickstart_rom_file_id|kickstart_rom_file)=' }
    if ($run -eq 'ocs') { $lines = $lines -replace '^chipset=.*', 'chipset=ocs' -replace '^chipset_compatible=.*', 'chipset_compatible=A500' }
    else { $lines = $lines -replace '^chipset=.*', 'chipset=ecs' }
    $lines += "kickstart_rom_file=$Rom", 'use_gui=no', "filesystem2=rw,DH0:Boot31:$boot,0", "uaehf0=dir,rw,DH0:Boot31:$boot,0"
    $cfg = Join-Path $WorkFolder "test31-$run.uae"
    Set-Content $cfg $lines -Encoding ASCII

    $p = Start-Process $WinUae -ArgumentList @('-f', "`"$cfg`"", '-s', 'win32.start_minimized=true',
        '-s', 'win32.iconified_pause=false', '-s', 'win32.inactive_pause=false') -WindowStyle Minimized -PassThru
    for ($i = 0; $i -lt 30 -and -not (Test-Path "$boot\done.txt"); $i++) { Start-Sleep 2 }
    Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    "=== $run"
    Get-Content "$boot\result.txt" -ErrorAction SilentlyContinue
}
