param(
    # A WinUAE config for a 3.1 machine (it is copied, never changed).
    [Parameter(Mandatory)][string]$Config,
    # An unencrypted Kickstart 3.1 ROM.
    [Parameter(Mandatory)][string]$Rom,
    # The 3.1 Workbench folder, for C:SetPatch, C:Execute and Libs (only copied).
    [Parameter(Mandatory)][string]$Workbench,
    # IconClean from the imager's SupportingFiles.zip (AmigaFiles\System\C\IconClean).
    [Parameter(Mandatory)][string]$IconClean,
    # icon.library v44 or later and RemLib (the imager installs both from Iconlib.lha).
    [Parameter(Mandatory)][string]$IconLibrary,
    [Parameter(Mandatory)][string]$RemLib,
    # Empty scratch folder.
    [Parameter(Mandatory)][string]$WorkFolder,
    [string]$WinUae = 'C:\Program Files\WinUAE\winuae64.exe'
)
# Issue 26: what does "C:iconclean SYS:WBSstartup/Disabled ..." (a folder that isn't there) do?
# Runs IconClean on SYS:WBStartup/Disabled (which exists) and then on the misspelt folder, and
# writes each return code. First it cleans the whole drive without QUIET, to see whether that
# already covers WBStartup/Disabled. The misspelt line is then run at the default FailAt, as the IconClean script
# is, to see whether the line after it is still reached.

#
# Result on 2026-12-17 (WinUAE, Kickstart 3.1 40.063, IconLib 46.4): the whole-drive run reports
# "Cleaning: Boot31:WBStartup/Disabled"; rc 5 for the existing folder (it has no icon of its own),
# rc 0 for the misspelt one, and the line after it is reached.

$latin1 = [Text.Encoding]::GetEncoding('iso-8859-1')
$boot = Join-Path $WorkFolder 'boot31-iconclean'
New-Item -ItemType Directory -Force "$boot\C", "$boot\S", "$boot\T", "$boot\WBStartup\Disabled" | Out-Null
Copy-Item "$Workbench\C\SetPatch", "$Workbench\C\Execute", $IconClean, $RemLib "$boot\C\"
Copy-Item "$Workbench\Libs" $boot -Recurse -Force
Copy-Item $IconLibrary "$boot\Libs\icon.library"
Get-ChildItem $Workbench -Filter *.info | Select-Object -First 2 | Copy-Item -Destination "$boot\WBStartup\Disabled\"

$good = 'C:IconClean >>SYS:out.txt SYS:WBStartup/Disabled -r sort name CENTRE QUIET'
$bad = 'C:IconClean >>SYS:out.txt SYS:WBSstartup/Disabled -r sort name CENTRE QUIET'
[IO.File]::WriteAllText("$boot\S\Startup-Sequence",
    "C:SetPatch QUIET`nC:RemLib >NIL: icon.library`nFailAt 30`nC:IconClean >>SYS:whole.txt SYS: -r sort name RESIZE CENTRE`n$good`nEcho >>SYS:log.txt `"existing folder: rc `$RC`"`n$bad`nEcho >>SYS:log.txt `"misspelt folder: rc `$RC`"`n" +
    "FailAt 10`nExecute S:IconClean`nEcho >SYS:done.txt `"done`"`n", $latin1)
[IO.File]::WriteAllText("$boot\S\IconClean",
    "$bad`nEcho >>SYS:log.txt `"the line after it was reached`"", $latin1)
Remove-Item "$boot\log.txt", "$boot\whole.txt", "$boot\out.txt", "$boot\done.txt" -ErrorAction SilentlyContinue

$lines = Get-Content $Config | Where-Object { $_ -notmatch '^(win32\.serial_port|filesystem2|uaehf\d|use_gui|kickstart_rom_file_id|kickstart_rom_file)=' }
$lines += "kickstart_rom_file=$Rom", 'use_gui=no', "filesystem2=rw,DH0:Boot31:$boot,0", "uaehf0=dir,rw,DH0:Boot31:$boot,0"
$cfg = Join-Path $WorkFolder 'test31-iconclean.uae'
Set-Content $cfg $lines -Encoding ASCII

$p = Start-Process $WinUae -ArgumentList @('-f', "`"$cfg`"", '-s', 'win32.start_minimized=true',
    '-s', 'win32.iconified_pause=false', '-s', 'win32.inactive_pause=false') -WindowStyle Minimized -PassThru
for ($i = 0; $i -lt 30 -and -not (Test-Path "$boot\done.txt"); $i++) { Start-Sleep 2 }
Start-Sleep 2
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
"done.txt written: $(Test-Path "$boot\done.txt")"
'--- log.txt'; Get-Content "$boot\log.txt" -ErrorAction SilentlyContinue
'--- IconClean output'; Get-Content "$boot\out.txt" -ErrorAction SilentlyContinue
'--- Cleaning the whole drive'; Get-Content "$boot\whole.txt" -ErrorAction SilentlyContinue | Where-Object { $_ -match 'Cleaning:' }
