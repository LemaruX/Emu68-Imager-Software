param(
    # A WinUAE config for a 3.1 machine (it is copied, never changed).
    [Parameter(Mandatory)][string]$Config,
    # An unencrypted Kickstart 3.1 ROM (the amiga-os-310-*.rom Amiga Forever files are encrypted).
    [Parameter(Mandatory)][string]$Rom,
    # The 3.1 Workbench folder, for C:SetPatch and C:Execute (only copied).
    [Parameter(Mandatory)][string]$Workbench,
    # Empty scratch folder.
    [Parameter(Mandatory)][string]$WorkFolder,
    [string]$WinUae = 'C:\Program Files\WinUAE\winuae64.exe'
)
# Issue 24: does a User-Startup whose last line is the imager's
#   ';Lines added by Emu68 Imager v2.3 - END
# stop the Startup-Sequence? Boots a small scratch folder from a copy of the config, twice: with
# that last line ("quote"), and with the same line without the "'" ("control"). Its Startup-Sequence
# runs User-Startup at FailAt 10, as the 3.1 and 3.9 Startup-Sequences the imager writes do just
# before LoadWB, then writes "after user-startup" and done.txt.
#
# Result on 2026-12-17 (WinUAE, Kickstart 3.1 40.063):
#   control: booted, in user-startup, last line next, after user-startup (done.txt written)
#   quote:   booted, in user-startup, last line next (nothing after: the Startup-Sequence stopped)

$latin1 = [Text.Encoding]::GetEncoding('iso-8859-1')
foreach ($run in 'control', 'quote') {
    $boot = Join-Path $WorkFolder "boot31-$run"
    New-Item -ItemType Directory -Force "$boot\C", "$boot\S" | Out-Null
    Copy-Item "$Workbench\C\SetPatch", "$Workbench\C\Execute" "$boot\C\"
    [IO.File]::WriteAllText("$boot\S\Startup-Sequence",
        "Echo >SYS:started.txt `"booted`"`nC:SetPatch QUIET`nFailAt 10`nIF EXISTS S:User-Startup`n  Execute S:User-Startup`nEndIF`n" +
        "Echo >>SYS:started.txt `"after user-startup`"`nEcho >SYS:done.txt `"done`"`n", $latin1)
    $last = if ($run -eq 'quote') { "';Lines added by Emu68 Imager v2.3 - END" } else { ';Lines added by Emu68 Imager v2.3 - END' }
    # As the imager writes it: LF line ends, no line end after the last line.
    [IO.File]::WriteAllText("$boot\S\User-Startup",
        ";Script created by Emu68 Imager v2.3`nEcho >>SYS:started.txt `"in user-startup`"`nEcho >>SYS:started.txt `"last line next`"`n$last", $latin1)
    Remove-Item "$boot\started.txt", "$boot\done.txt" -ErrorAction SilentlyContinue

    $lines = Get-Content $Config | Where-Object { $_ -notmatch '^(win32\.serial_port|filesystem2|uaehf\d|use_gui|kickstart_rom_file_id|kickstart_rom_file)=' }
    $lines += "kickstart_rom_file=$Rom", 'use_gui=no', "filesystem2=rw,DH0:Boot31:$boot,0", "uaehf0=dir,rw,DH0:Boot31:$boot,0"
    $cfg = Join-Path $WorkFolder "test31-$run.uae"
    Set-Content $cfg $lines -Encoding ASCII

    $p = Start-Process $WinUae -ArgumentList @('-f', "`"$cfg`"", '-s', 'win32.start_minimized=true',
        '-s', 'win32.iconified_pause=false', '-s', 'win32.inactive_pause=false') -WindowStyle Minimized -PassThru
    for ($i = 0; $i -lt 30 -and -not (Test-Path "$boot\done.txt"); $i++) { Start-Sleep 2 }
    Start-Sleep 2
    Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    "=== $run (done.txt written: $(Test-Path "$boot\done.txt"))"
    Get-Content "$boot\started.txt" -ErrorAction SilentlyContinue
}
