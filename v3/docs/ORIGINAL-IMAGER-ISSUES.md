# Issues found in the current imager

Problems found in the current (PowerShell) imager while rebuilding it as v3. Each entry was
shown to happen by running the imager's own code or by testing on hardware. Anything not
tested is marked as such. These are gathered here to report to the maintainer together.

Each entry has a suggested fix. The fixes come from reading the code and haven't been run in the
current imager. The code they refer to is the same on upstream Development at 26c20a0.

The test scripts are in [original-imager-tests](original-imager-tests). Run them with Windows
PowerShell 5.1.

**Status:** "Not reported" means it hasn't been sent yet. When something is sent, write where
and when.

---

## How Emu68 1.0.7 and 1.1 take their settings

This was checked against the Emu68 release files themselves (`Test-Emu68Options.ps1`), the
Emu68 and unicam.resource source, and the imager's templates (SupportingFiles v0.43).

- **1.0.7 (Release):** the imager writes `cmdline.txt` and `config.txt` from `configlegacy.txt`.
  The legacy template has no `[DTOVERLAY_…]` lines, so all Emu68 settings go in `cmdline.txt`.
  Its Unicam driver (unicam 0.3.0, 28.11.2025) reads `unicam.boot`, `unicam.integer`,
  `unicam.smooth`, `unicam.b=`, `unicam.c=`, `unicam.aspect=`, `unicam.scaler=`, `unicam.phase=`,
  `unicam.mode=`, `unicam.size=` and `unicam.offset=` from the command line. It has no scan line
  option and no C790 option.
- **1.1 Beta (WIP):** the imager writes only `config.txt`, from `config11.txt`. The 1.1 Beta has no
  "Emu68 Cmdline" package. Settings are `dtparam=` lines after each `dtoverlay=`. Its Unicam
  driver (unicam 1.7, 06.05.2026) reads only the device tree; nothing reads `unicam.*` from the
  command line any more.
- **1.1 Alphas (Rondoval, Interpreter; hidden):** the imager writes both files.

## 1. Unticking "Enable Scanlines" doesn't turn scan lines off

- **Which version:** also in the released version (`main`, fb401d1): both files are the same there (read, not run).
- **Where:** `Assets/UIActions/EditUnicamSettings/WPF_EditUnicamSettingsWindow_Unicam_EnableScanLines_checkBox.ps1`
  and `WPF_EditUnicamSettingsWindow_OK_Button.ps1`
- **What happens:** unticking the box only hides the sliders. The OK button still saves the
  slider values, and they are still written out.
- **How it was shown:** `Test-Scanlines.ps1` runs the real Unicam window (its XAML and
  handlers) without showing it:

  | Case | Saved | cmdline.txt | config.txt |
  |---|---|---|---|
  | Sliders 2 and 3, box ticked | 2, 3 | `scanline=2,3` | `sc=2`, `scl=3` |
  | Sliders 2 and 3, then box unticked | 2, 3 | `scanline=2,3` | `sc=2`, `scl=3` |

- **Effect:** on 1.1 the leftover `dtparam=sc=` and `scl=` lines are read by Emu68, so scan lines
  stay set. (Emu68 1.1 only sends them to the Framethrower when Unicam starts on boot and the
  chip is FT: `unicam.resource` `src/init.c`.)
- **Expected:** unticked means no scan lines: nothing saved and nothing written.
- **v3:** unticking clears both values.
- **Suggested fix:** in `WPF_EditUnicamSettingsWindow_OK_Button.ps1`, save the slider values only
  when `..._Unicam_EnableScanLines_checkBox.IsChecked` is true, and otherwise set both
  `UnicamScanLinesNonLaced` and `UnicamScanLinesLaced` to `$null`.
- **Status:** not reported.

## 2. Emu68 1.0.7 doesn't read the `scanline=` the imager writes to cmdline.txt

- **Which version:** also in the released version (`main`, fb401d1): `Update-CmdlineTxt.ps1` lines 46 and 47 write the same `scanline=` (read, not run).
- **Where:** `Get-CmdlineTxt.ps1` adds `scanline=<non-laced>,<laced>` to the Emu68 line.
- **What was checked:** nothing the imager installs for 1.0.7 contains the word "scanline":
  both 1.0.7 kernels (`Emu68-pistorm`, `Emu68-pistorm32lite`, with the built-in Unicam driver
  unicam 0.3.0), VideoCore.card, or the Emu68-tools package. The 1.0.7 source and the
  unicam.resource source of that time have no scan line code either. Code to send scan lines
  to the Framethrower was added to unicam.resource on 2026-05-06, after 1.0.7.
  `Test-Emu68Options.ps1` reports `scanline=` as not found in 1.0.7. Every other name the imager
  writes to `cmdline.txt` is found.
- **How scan lines actually work:** the Framethrower draws them itself (firmware source,
  PiStorm/Framethrower_Denise at commit d24348b, 2026-01-12, `Firmware/Framethrower_Denise.c`). Its level is held in memory
  and starts at 4 (none) at power-on. Something on the Amiga has to send it a "set scan lines"
  command (`CMD_SET_SCANLINE`). In this firmware `CMD_SAVE_SETTING` is defined but not
  handled, so nothing is kept in flash.
  - **Emu68 1.1** sends it at boot, from `dtparam=sc=` and `scl=` (when Unicam starts on boot
    and the chip is FT).
  - **Emu68 1.0.7** sends nothing.
  - **The Framethrower's own Amiga tool** sends it: `fttool scanline=2,4` (added 2025-12-28,
    `Amiga/fttool.c`). It uses the same `scanline=N,L` wording the imager puts in `cmdline.txt`.
- **So:** scan lines can be used with 1.0.7, by running `fttool`, but the imager's
  `scanline=` in `cmdline.txt` doesn't reach the Framethrower on 1.0.7.
- **Source check:** on 1.0.7 the Unicam driver reads its options from
  `cmdline.txt` with `FindToken` (unicam.resource at 17f1966, 2025-11-08, the last commit before
  1.0.7: `src/init.c:110` reads `unicam.boot`). That version has no `scanline` anywhere. The
  first commit that mentions scan lines is c87a848 (2026-05-06), and it reads them from the
  device tree (Emu68 1.1), not from `cmdline.txt`. Confirmed from the source and the 1.0.7
  binaries, so no hardware test is needed.
- **Suggested fix:** Emu68 1.0.7 can't be made to read it, so for the Release version don't offer
  the scan line settings (and don't write `scanline=`), or say next to them that they have to be
  set on the Amiga with `fttool scanline=N,L`.
- **Status:** not reported.

## 2a. The two scan line rules disagree about 0 (minor)

- **Which version:** also in the released version (`main`, fb401d1): the same two tests are `Update-CmdlineTxt.ps1` line 46 and `Get-ConfigTXT.ps1` line 95, and the sliders have no starting value there either (read, not run).
- **Where:** `Get-CmdlineTxt.ps1` tests the values as true or false, so 0 counts as not set.
  `Get-ConfigTXT.ps1` tests for empty, so 0 counts as set.
- **What happens:** with both sliders at 0, `cmdline.txt` has no `scanline=`, but `config.txt`
  gets `dtparam=sc=0` and `dtparam=scl=0` (`Test-Scanlines.ps1`, case C).
- **Why it matters:** 0 is the strongest scan lines, and 4 is none. The Framethrower firmware's
  `set_brightness_fast_levels` leaves the line alone at 4, darkens it to about 75% at 3, and so
  on down to 0; its power-on level is 4. The imager's sliders start at 0, so ticking Enable
  Scanlines and leaving the sliders alone asks for the strongest scan lines (on 1.1).
  Emu68's own default is also 4: `src/overlays/unicam.dts` in 1.1 has
  `scanlines = <4>; // 0..4 == strongest..none`.
- **v3:** uses Emu68's scale, labelled "0 (strongest)" to "4 (none)", and starts at 4.
- **Suggested fix:** in `Get-CmdlineTxt.ps1` line 39, test the two values with
  `[string]::IsNullOrWhiteSpace`, as `Get-ConfigTXT.ps1` does, and give both sliders in
  `Window_EditUnicamSettings.xaml` `Value="4"`.
- **Status:** not reported.

## 3. The RTG Workbench screen mode ID doesn't exist

- **Which version:** only in the new install code on upstream Development (commit 091f750, 15 December 2026). The released version (`main`, fb401d1) has no `Write-ScreenModes`; it takes the mode from the sheet through `Get-ScreenModePrefs`. That wasn't tested.
- **Where:** `Write-ScreenModes.ps1` line 53 writes the resolution's DisplayID + 3 to
  `ScreenMode.prefs`.
- **What happens:** with the default P96 resolutions, 1280x720 has DisplayID `0x50021000`, so
  `ScreenMode.prefs` gets `0x50021003`. That mode doesn't exist.
- **Why:** the last digit, 3, picks BGRA, but only within the 32bit group, which starts at
  +0x300. BGRA is base **+0x303**.
- **How it was shown:** `Picasso96Settings` was generated with the imager's own code and put on
  a real A600 (PiStorm, Emu68). It was checked byte for byte, and the modes were listed. For 1280x720:
  - `0x50021003`: no such mode (opening a screen on it fails, error 6)
  - `0x50021000` 8bit; `0x50021100` 16bit PC, `0x50021101` 15bit PC; `0x50021200` 24bit RGB,
    `0x50021201` 24bit BGR, `0x50021202` 16bit BGR, `0x50021203` 15bit BGR;
    `0x50021300` to `0x50021303` 32bit ARGB, ABGR, RGBA, **BGRA**
  - All 57 resolutions in the list have the same offsets from their base ID.
- **Suggested fix:** line 53, `+ 3` → `+ 0x303`. For 1280x720 that gives `0x50021303`, the
  32bit BGRA mode.
- **Depth is fine:** in Picasso96 the depth comes with the mode: one mode per resolution and
  depth, with no separate depth setting in Workbench (seen on a real Amiga). Every RTG row in the
  sheet has DefaultDepth 24, and the imager's depth slider is off for RTG, so it always saves
  depth 24, which is what the 32bit BGRA mode opens at.
- **Possible later (a choice, not a bug):** offer the 8, 16 or 24 bit mode of the chosen
  resolution instead of always 32bit BGRA.
- **Not tested:** booting Workbench with the wrong ID saved, or with the fixed ID saved.
- **v3:** RTG depth fixed at 24 as in the original; use +0x303 when porting
  `Write-ScreenModes`.
- **Status:** reported on 2026-12-16.

## 4. Screen mode colour depths in the sheet are too low

- **Which version:** also in the released version (`main`, fb401d1): it loads the same sheet (GID 765528653) with the same MaxDepthOCS and MaxDepthECS values (read, not run).
- **Where:** input data sheet, `ScreenModesWB`, columns `MaxDepthOCS` and `MaxDepthECS`.
- **What happens:** screens were opened at depths 1 to 8 on a real A600 (ECS) and in WinUAE
  set to OCS (an emulator):
  - Hires 640x256 and 640x512: real maximum 4 on OCS and ECS. Sheet: OCS 3, ECS 4.
  - Lores 320x256 and 320x512: real maximum 5 on OCS and ECS. Sheet: OCS 3, ECS 4.
  - SuperHires 1280 (ECS only): real maximum 2. Sheet: 2 (correct).
- **Suggested fix:** in the sheet, Hires OCS 3 → 4, Lores OCS 3 → 5, Lores ECS 4 → 5.
- **Tested on:**
  - AmigaOS 3.2: the A600 (real ECS, graphics.library 47), and WinUAE set to OCS with the
    Kickstart 3.2.1 A600 ROM.
  - Kickstart 3.1 (40.063): WinUAE set to ECS and to OCS, with SetPatch and the PAL monitor
    loaded (`Test-OcsEcsDepths31.ps1`, `depthtest.c`). Same results as 3.2: lores and lores
    interlaced 5, hires and hires interlaced 4, on both chipsets; SuperHires 2 on ECS, not
    available on OCS. Each mode's own MaxDepth in the display database says the same.
- **Not tested:** AmigaOS 3.9 (no test install; it runs on the 3.1 ROM, but its updates can
  replace graphics.library), NTSC modes and the double-scan modes. OCS was tested in an emulator only.
- **Status:** reported on 2026-12-16. v3 waits for the sheet before refreshing its built-in copy.

## 5. Loading a settings file with no languages adds a language called "LanguagesDetails"

- **Which version:** only on upstream Development, not in the released version. Settings files from the released version (`main`, fb401d1) have no languages (read, not run).
- **Where:** `Get-SettingsDataforSave .ps1` writes `LanguagesDetails` (with no `;`) when no
  languages are chosen. `Read-SettingsFile.ps1` removes `LanguagesDetails;` (with a `;`), so
  nothing is removed, and the whole word is added as a language.
- **How it was shown:** `Test-SettingsQuirks.ps1` runs the save and load lines: the saved row
  is `LanguagesDetails`, and after loading there is 1 language, "LanguagesDetails".
- **Not tested:** what this does later in an install.
- **Suggested fix:** in `Read-SettingsFile.ps1`, take everything after the first field, which gives
  nothing when there are no languages:
  `$FoundLanguages = @($_.split(';') | Select-Object -Skip 1)`.
- **Status:** not reported.

## 6. A ";" in a setting, such as the Wi-Fi password, is cut off when loaded

- **Which version:** also in the released version (`main`, fb401d1): it writes `Setting;WifiPassword;` and the value without quotes, and reads the file with `ConvertFrom-Csv` split on `;` (read, not run).
- **Where:** `Get-SettingsDataforSave .ps1` writes values as they are (for example
  `Setting;WifiPassword;<password>`). `Read-SettingsFile.ps1` reads the line as `;`-separated
  with three columns.
- **How it was shown:** `Test-SettingsQuirks.ps1`: the password `abc;def` is saved as
  `Setting;WifiPassword;abc;def` and loads back as `abc`.
- **v3:** writes such values in quotes, which the current imager's reader reads back correctly.
- **Suggested fix:** in `Get-SettingsDataforSave .ps1`, put the SSID and Wi-Fi password in quotes,
  doubling any quote inside them:
  `"Setting;WifiPassword;`"$("$($Script:GUIActions.WifiPassword)".Replace('"','""'))`""`.
  The loader reads the row with `ConvertFrom-Csv`, which understands the quotes.
- **Status:** not reported.

## 7. The Amiga disk row in a settings file is always blank

- **Which version:** also in the released version (`main`, fb401d1): the RDB row is built from `$_.PartitionName` of the `Get-Variable` list in the same way (read, not run).
- **Where:** `Get-SettingsDataforSave .ps1` reads `$_.PartitionName` and `$_.Partition` from
  the results of `Get-Variable`, but those objects only have `Name` and `Value`.
- **What happens:** every Amiga disk is saved as `RDBDetails;;;;;;;`.
- **How it was shown:** `Test-SettingsQuirks.ps1` writes `RDBDetails;;;;;;;` for a test
  variable. The sample settings files made by running the real save code show the same row.
- **Effect, from the code:** `Read-SettingsFile.ps1` reads this row to restore each Amiga disk's
  `NextPartitionNumber` and `ID76PartitionParent`, matching on the name. With a blank name nothing
  matches, so neither is restored. What that changes for the user has not been tested.
- **v3:** writes the same blank row, so files stay identical between the two imagers.
- **Suggested fix:** use the variable's own properties: `$($_.Name)` for the name and
  `$($_.Value.DiskType)`, `$($_.Value.DiskSizeBytes)` and so on for the rest. Loading would then
  restore these values for the first time, so save and load a layout to check it.
- **Status:** not reported.

## 8. Integer scaling is written as `dtparam=integer`, but Emu68 1.1 calls it `int`

- **Which version:** also in the released version (`main`, fb401d1): `Get-ConfigTXT.ps1` writes `dtparam=$($DTParamPrefix)integer` (read, not run).
- **Where:** `Get-ConfigTXT.ps1`, Unicam block: `dtparam=integer`.
- **What happens:** the 1.1 Beta's `unicam.dtbo` has no `integer` parameter; integer scaling is
  `int`. The imager's own `config11.txt` template also lists it as `int`.
- **How it was shown:** `Test-Emu68Options.ps1`: `dtparam=integer` is not accepted by
  `unicam.dtbo`. (On 1.0.7 the `cmdline.txt` name `unicam.integer` is correct.) Checked too against
  `src/overlays/unicam.dts` at the `v1.1.0-beta.1` tag, and the Pi base device tree files in that
  release, none of which has an `integer` parameter.
- **Not tested on hardware:** what the Pi firmware does with a parameter the overlay doesn't
  have. Integer scaling can't be turned on by it, either way.
- **Suggested fix:** in `Get-ConfigTXT.ps1` line 93, write `dtparam=int`.
- **Status:** not reported.

## 9. The SD card speed is written as `dtparam=Speed=`, but Emu68 1.1 calls it `clock`

- **Which version:** also in the released version (`main`, fb401d1): `Get-ConfigTXT.ps1` writes `dtparam=Speed=` (read, not run).
- **Where:** `Get-ConfigTXT.ps1`, the SDHC and EMMC blocks: `dtparam=Speed=<MHz>`.
- **What happens:** neither `sdhc.dtbo` nor `emmc.dtbo` has a `Speed` parameter. The speed is
  `clock` (`hs-clock-mhz`). The imager's own `config11.txt` template also says `clock=num`.
- **How it was shown:** `Test-Emu68Options.ps1`: `dtparam=Speed` is not accepted by either overlay.
  Checked too against `sdhc.dts` and `emmc.dts` at the `v1.1.0-beta.1` tag, and the Pi base device
  tree files in that release, none of which has a `Speed` parameter. The imager only offers the
  speed setting for the Beta and Alpha versions.
- **Not tested on hardware:** whether the SD card then runs at the default 50 MHz, which is what
  the overlays set.
- **Suggested fix:** in `Get-ConfigTXT.ps1` lines 66 and 76, write `dtparam=clock=<MHz>`.
- **Status:** not reported.

## 10. DMA and IRQ are written for the Pi 3 SD driver, which doesn't have them

- **Which version:** also in the released version (`main`, fb401d1): `Get-ConfigTXT.ps1` writes the DMA and IRQ lines (read, not run).
- **Where:** `Get-ConfigTXT.ps1` writes `dtparam=dma` and `dtparam=irq` after both
  `dtoverlay=sdhc` (Pi 3, Zero 2) and `dtoverlay=emmc` (Pi 4, CM4).
- **What happens:** in the 1.1 Beta, only `emmc.dtbo` has `dma` and `irq`; `sdhc.dtbo` doesn't.
  The `config11.txt` template's comments say SDHC has them, so the template is wrong too.
- **How it was shown:** `Test-Emu68Options.ps1`.
- **Not tested on hardware.** On a Pi 4 these options do apply.
- **Suggested fix:** in `Get-ConfigTXT.ps1`, remove the `dtparam=dma` and `dtparam=irq` lines
  (63-64) from the `[DTOVERLAY_SDHC]` block only, and correct the SDHC comments in `config11.txt`.
- **Status:** not reported.

## 11. A GPT disk can't be written: the GPT commands are in the MBR form

- **Which version:** only on upstream Development, not in the released version. The released version (`main`, fb401d1) only writes MBR disks; GPT stops with "Error in Coding" (read, not run).
- **Where:** `Get-DiskStructurestoMBRGPTDiskorImageCommands.ps1` builds the same commands for
  MBR and GPT: `<type> part add <path> <code> <size> --start-sector <n>` and
  `<type> part format <path> <number> <volume name>`. Same on upstream Development (091f750).
- **What happens:** HST Imager's GPT commands take more: `gpt part add <path> <type> <name> <size>`
  and `gpt part format <path> <number> <type> <name>`. So the first `gpt part add` stops with
  "Required argument missing for command: 'add'" (exit code 1), and nothing after it runs.
  The `gpt part format` line is also missing its type (it would read the volume name as the type).
- **How it was shown:** `Test-GptCommands.ps1`, with hst.imager.exe 2.0.719, the version the
  imager downloads (zip and exe hashes match the sheet). The GPT default System partition fails at
  `gpt part add`. The same steps for MBR all work. The commands were built as the code builds them,
  not by a full imager run.
- **Also, from the code (matters once the above is fixed):** the GPT System partition's code
  ("System") matches no PartitionCodeEmu68Imager in the sheet, so its type would be empty in
  `gpt part add`. And `Get-CopyFilestoDiskCommands.ps1` copies only FAT32 and System partitions,
  not GPT Data, although `Add-InterimDriveFolders` makes a folder for the Data partition ("Shared")
  and the sheet's "Shared FAT32 Folders" package puts Install and Kickstarts folders in it. The
  FAT32 copies also always go to `\MBR\<n>`, even on a GPT disk.
- **Suggested fix:** for GPT, build `gpt part add <path> <type> <name> <size> --start-sector <n>` and
  `gpt part format <path> <number> <type> <name>`; give the sheet's GPT System row a
  PartitionCodeEmu68Imager of `System`; and in `Get-CopyFilestoDiskCommands.ps1` include `Data`
  partitions and use `\GPT\` when the disk is GPT.
- **Status:** not reported.

## 12. On MBR, files for a FAT32 partition after the ID 76 partition go to the wrong partition

- **Which version:** also in the released version (`main`, fb401d1): it numbers the FAT32 partitions only, in the same way (read, not run).
- **Where:** `Get-CopyFilestoDiskCommands.ps1` copies each FAT32 partition's files to
  `<path>\MBR\<n>`, where `n` counts only the FAT32 partitions (1, 2, ...), not the partition's
  number on the disk.
- **What happens:** with a shared FAT32 partition added after the ID 76 partition (partitions:
  1 Emu68 boot, 2 ID 76, 3 Shared_1), the shared partition's copy goes to `MBR\2`, the ID 76
  partition, and stops with "No partition table in path" (exit code 1). It fails even when the
  shared folder is empty, which is the usual case. A FAT32 partition before the ID 76 partition
  is numbered correctly.
- **How it was shown:** `Test-Fat32CopyNumbers.ps1`, with hst.imager.exe 2.0.719: the boot
  partition's file is copied; the `MBR\2` copy fails, with files and with an empty folder.
  Commands built as the code builds them, not by a full imager run.
- **Suggested fix:** in `Get-CopyFilestoDiskCommands.ps1`, go through all the partitions, add one to
  the number for every partition, and copy only for the FAT32 ones.
- **Status:** not reported.

## 13. "Enable Buptest" does the opposite in cmdline.txt (Emu68 1.0.7)

- **Which version:** only on upstream Development, not in the released version. The released version (`main`, fb401d1) adds `buptest` only when Enable Buptest is ticked (Kickstart 3.2), which is the right way round (read, not run).
- **Where:** `Write-PackageInstallLines.ps1` lines 150-160. `$CmdlineNoBupTest` is made *without*
  the `-NoBuptest` switch, so it has buptest. When Enable Buptest is ticked, `cmdline.txt` is made
  *with* `-NoBuptest`, and the version with buptest goes to `cmdline.txt.bak`.
- **What happens** (Kickstart 3.2 with the OS installed, the only case `Get-CmdlineTXT` adds it):
  - Ticked: `cmdline.txt` = `sd.unit0=rw emmc.unit0=rw` (no buptest);
    `cmdline.txt.bak` = `buptest=512 bupiter=1 sd.unit0=rw emmc.unit0=rw`.
  - Unticked: `cmdline.txt` = `buptest=512 bupiter=1 sd.unit0=rw emmc.unit0=rw`.
  The run summary calls the option "Bup Test Enabled on First Boot". `config.txt` (1.1) does it
  the right way round: ticked gives buptest in `config.txt` and none in `config.txt.bak`.
  `cmdline.txt` is used by the Release (1.0.7) and the hidden WIP versions.
- **What it leads to:** after the first boot, `S/OneTimeRun/Pi4vsPi3_Pistorm` (SupportingFiles)
  deletes `Emu68Boot:cmdline.txt` and renames `cmdline.txt.bak` to it, as it does for
  `Config.txt.bak`. So with the box ticked the first boot runs without the bus test and every boot
  after it runs with it; unticked, every boot runs with it.
- **How it was shown:** `Test-BuptestFiles.ps1` runs the imager's own `Get-CmdlineTXT` with the
  template from SupportingFiles v0.43, wired as those lines are. `Test-CmdlineBusTest.ps1` runs
  `Write-PackageInstallLines` itself on the "Emu68 Cmdline" rows and SupportingFiles.zip, ticked
  and unticked, and gives the same files.
- **Not tested:** booting a 1.0.7 card with these files.
- **Suggested fix:** in `Write-PackageInstallLines.ps1`, mirror the `config.txt` lines above it:
  make `$CmdlineNoBupTest` with `-NoBuptest`; when Enable Buptest is ticked, write
  `Get-CmdlineTXT` without the switch to `cmdline.txt` and `$CmdlineNoBupTest` to
  `cmdline.txt.bak`; otherwise write `$CmdlineNoBupTest` to `cmdline.txt`.
- **Status:** not reported.

---

## 14. With RTG, `ScreenMode.prefs` gets no screen size or colour depth

- **Which version:** only in the new install code on upstream Development (commit 091f750, 15 December 2026). The released version (`main`, fb401d1) has no `Write-ScreenModes`; it writes `ScreenMode.prefs` through `Get-ScreenModePrefs` instead. That wasn't tested.
- **Where:** `Write-ScreenModes.ps1` line 65. It reads `$ScreenModeNativeDefault`, which doesn't
  exist; the variable set on line 49 is `$ScreenModeDetailsNativeDefault`.
- **What happens:** with RTG chosen, `Prefs/Env-Archive/Sys/ScreenMode.prefs` has the PAL High Res
  mode number (`$00029000`) with width 0, height 0 and depth 0. The `.User` and `.UAE` files are
  not affected by this.
- **How it was shown:** `New-ScreenModeFixtures.ps1` runs the imager's own `Write-ScreenModes`
  into a temporary folder.
- **Not tested:** what the Amiga does with that file. The script that uses it isn't in this
  repository.
- **Suggested fix:** pass `-Width $ScreenModeDetailsNativeDefault.Width`, `-Height
  $ScreenModeDetailsNativeDefault.Height` and `-Depth
  $ScreenModeDetailsNativeDefault.DefaultDepth`. Use `DefaultDepth` (3), not `Depth`: that column
  says 8, more than OCS or ECS can show in this mode.
- **Status:** not reported.

---

## 15. Unticked packages still get their folders and icon changes

- **Which version:** the four filters are in the new install code on upstream Development (commit 091f750, 15 December 2026). In the released version (`main`, fb401d1), `Get-PackageSources` only lists ticked packages, and `Write-AmigaFilestoInterimDrive.ps1` filters these rows by that list (lines 201, 553, 584, 754 and 887). The `Get-NewInstallPathFolders` part is also in the released version: the file is the same there (read, not run).
- **Where:** `Get-InstallRequirements.ps1` lines 89 to 100. The ScriptModify,
  FileContentsModifyPath, FolderstoAdd and InfoFiles rows are kept with
  `.where({ $ValidPackages[$_.PackageName] })`. `Get-PackagestoInstall` lists every selectable
  package, ticked or not, with `PackageSelected` true or false. Any entry counts as true, so the
  rows of unticked packages are kept too.
- **What happens:** with AmigaAmp and Directory Opus unticked on the Software page, the folder list
  still has `System:Programs\AmigaAMP`, `System:Programs\AmigaAMP\Recordings`,
  `System:Programs\DOpus` and `System:Programs\DOpus\Docs`, and Directory Opus's InfoFiles row is
  still kept. Packages this affects in the current input data: FoldersToAdd has rows for Amelinium,
  AmigaAmp, AmigaTestKit, AmiSpeedTest, BSDSockTest, Demo - State of the Art, DirectoryOpus,
  Emu68 Imager Documentation, Github Downloader, HippoPlayer, Ibrowse, SnoopDos, SysInfo and
  xSysInfo; FileContentsModifyPath has Ibrowse; InfoFiles has DirectoryOpus.
  `Get-NewInstallPathFolders` (used in the same place) also looks at every package on the page:
  with AmigaAmp unticked and moved to `Work:Music\AmigaAMP`, it adds `Work:Music` and
  `Work:Music\AmigaAMP`.
- **How it was shown:** `Test-UntickedPackageExtras.ps1` runs the imager's own
  `Get-SelectablePackages`, `Get-PackagestoInstall` and `Get-InputFileCSV` with the same filters.
- **Not tested:** a full image write, to see the empty folders and icon change on the disk.
- **Suggested fix:** in those four filters, use
  `.where({ $ValidPackages[$_.PackageName].PackageSelected })`. In `Get-NewInstallPathFolders`, keep only
  packages that are offered and ticked: add `$_.PackageinScope -and $_.PackageNameUserSelected -and`
  to the start of its `.Where` condition.
- **Status:** not reported.

---

## 16. After a package's files are listed once, changing its folder again is ignored

- **Which version:** also in the released version (`main`, fb401d1): `$RowDatatoUse = $RowData` is `Get-InputFileCSV.ps1` line 107 there (read, not run).
- **Where:** `Get-InputFileCSV.ps1`. `$RowDatatoUse = $RowData` doesn't copy the row, so writing
  the user's folder into `$RowDatatoUse` changes the loaded table (`$Script:InputCSVs`) itself.
  The next time the table is read, the row no longer has the usual folder, so the new one isn't
  applied. The table is only loaded once, when the imager starts.
- **When it happens:** `Confirm-UserFiles -Picasso96` reads PackagestoInstall when the Run options
  window opens, if a Picasso96 `.lha` is in the Picasso96 user files folder. Writing the image
  (`Get-InstallRequirements`) reads it again. So: move a package, press Run, close the Run options
  window without going ahead, move the package somewhere else (or back), press Run again. The files still go to the
  first folder. (From reading the code; the steps weren't done in the imager.)
- **How it was shown:** `Test-PackagePathChanges.ps1`. AmigaAmp moved to `Music\AmigaAMP`, then to
  `Tools\AmigaAMP`, then back to `Programs\AmigaAMP`: after each change `AmigaAMP.info` is still
  listed for `System:Music\AmigaAMP\AmigaAMP.info`.
- **Not tested:** pressing the buttons in the imager itself, and the disk it then writes.
- **Suggested fix:** in `Get-InputFileCSV.ps1`, copy the row before changing it:
  `$RowDatatoUse = $RowData.Clone()`.
- **Status:** not reported.

---

## 17. Moving a package doesn't move its extra folders

- **Which version:** also in the released version (`main`, fb401d1): the FolderstoAdd branch is the same, `Get-InputFileCSV.ps1` lines 119 to 123 (read, not run).
- **Where:** `Get-InputFileCSV.ps1`, the FolderstoAdd branch. It checks the row's `DestinationPath`
  for the package's usual folder, but the FoldersToAdd table has no `DestinationPath` column (it
  has `LocationtoInstall`). From reading the code: with the column missing the index is -1, so it
  checks the last cell of the row instead, which never has the folder.
- **What happens:** with AmigaAmp moved to `Music\AmigaAMP`, FolderstoAdd still lists
  `System:Programs\AmigaAMP` and `System:Programs\AmigaAMP\Recordings`.
  From reading `Get-NewInstallPathFolders`: it adds `Music` and `Music\AmigaAMP`, but not
  `Music\AmigaAMP\Recordings`.
- **How it was shown:** `Test-PackagePathChanges.ps1` (last two lines of its output).
- **Not tested:** the disk written, to see the empty folders in the old place.
- **Suggested fix:** look for the usual folder in `LocationtoInstall` for FolderstoAdd. Set
  `$PathIndex = if ($CSV -eq "FolderstoAdd") { $IndexLocationtoInstall } else { $IndexDestinationPath }`
  and use `$RowDatatoUse[$PathIndex]` in the `IndexOf` test and in the FolderstoAdd `replace`.
- **Status:** not reported.

---

## 18. Most links in the installed Emu68 Imager documentation are broken

- **Which version:** the link rewriting is the same in the released version (`main`, fb401d1); the unset page path is only in the new code on upstream Development (commit 091f750, 15 December 2026). Not run on the released version.
- **What happens:** with the current `Emu68Documentation.zip` and input data, 53 of the 55
  relative links and images in the pages installed to `System:PiStorm/Docs` lead nowhere:
  - 30 links go to `.md` pages (`support.md`, `faqs.md` …). Only the `.html` pages are installed.
  - 23 images are linked as `images/Version2/<name>.png` (or `images/<name>.png`) next to the page,
    but PackagestoInstall puts them in `Docs\images\<name>.png` (without `Version2`) or
    `Docs\html\<name>.png`. For example `Docs/Emu68-Imager.html` shows
    `images/Version2/StartupScreen.png`, which isn't installed at all.
- **Why:** `Update-Emu68ImagerDocumentation` rewrites links of the form `/Emu68-Imager/…` and
  `https://mja65.github.io/Emu68-Imager/…`; the pages don't use those any more. Separately, it
  decides whether a page is the top page from `$Emu68ImagerDocumentationPath`, which is no longer
  a parameter and isn't set anywhere (an older version passed it), so every page would get the
  `../` form. With today's pages neither rewrite matches, so this part makes no difference now.
- **How it was shown:** `Test-DocumentationLinks.ps1` installs the package into a temporary folder
  with the imager's own ZIP reader, `Update-Emu68ImagerDocumentation`, `Export-TextFile` and
  `Copy-BytestoFile`, as `Write-PackageInstallLines` does, then checks every relative link.
- **Not tested:** viewing the pages in a browser on the Amiga.
- **Suggested fix:** in `Update-Emu68ImagerDocumentation`, change `href="<name>.md"` to the
  installed page (`html/<name>.html` from the top page, `<name>.html` from the others), and install
  every image at the path the pages use (for example `Docs\images\Version2\StartupScreen.png`, and
  under `Docs\html\images\…` for the pages in `html`), or rewrite the `src` to where the images
  are. Give the function a `-Emu68ImagerDocumentationPath` parameter again and pass
  `$line.DestinationPath`.
- **Status:** not reported.

---

## 19. A download that isn't an archive stops the install (genet.device for Emu68 1.0.7)

- **Which version:** only in the new install code on upstream Development (commit 091f750, 15 December 2026). The released version (`main`, fb401d1) does this step another way and wasn't tested.
- **What happens:** `Write-PackageInstallLines` opens each download by its extension and only knows
  `.lha`, `.zip` and `.lzx` (and `.card`, which it reads as a plain file). Anything else gets
  `Unexpected file: "…" found` and `exit`. With today's input data, "genet.device - SANA 1.x" is
  installed for Emu68 Release (1.0.7) with any network stack except lwip-amiga (GENETVersions), and
  its download is the bare file `genet.device` (PackageSources `Release-NoArchive`, SourceLocation
  `genet.device`). So the default choices (Release, Roadshow demo) reach it.
  The hidden "WIP (Rondoval)" version's `.gz` files would stop in the same way.
- **How it was shown:** `Test-BareFileDownloads.ps1` runs the imager's own `Get-SelectablePackages`,
  `Get-PackagestoInstall` and `Get-PackageDownloadList` for Release, Kickstart 3.2.3 and the
  Roadshow demo (62 downloads), then hands each download that isn't `.lha`, `.zip`, `.lzx` or
  `.card` to `Write-PackageInstallLines`, as `Write-ImageCreation` and
  `Invoke-SequentialFileOperation` do. Only `genet.device` is one; it prints the error and exits.
- **Not tested:** a whole run of the imager (including whether `genet.device` downloads).
- **Suggested fix:** treat any download that isn't an archive the way `.card` is treated: set
  `$IsArchive = $SourceLocationExtension -in '.lha', '.zip', '.lzx'`, use `$IsArchive` in place of
  `$SourceLocationExtension -ne ".card"` (line 22) and `-not $IsArchive` in place of
  `$SourceLocationExtension -eq ".card"` (lines 45, 102 and 171). The file is then read from the
  downloads folder and copied to `Devs\Networks\genet.device`.
- **Status:** not reported.

---

## 20. Missing OS 3.9 install media aren't reported

- **Which version:** also in the released version (`main`, fb401d1): the same line is `Compare-CDHashes.ps1` line 180 there.
- **What happens:** for Workbench 3.9 (the only version installed from a CD), the install media
  check never lists anything as missing. With an empty folder it finds nothing and reports
  nothing missing; with only the OS 3.9 CD, it finds the CD and doesn't mention Boing Bags 1 and 2,
  which are needed. The ADF check used for the other versions lists missing disks correctly.
- **Why:** `Compare-CDHashes.ps1` line 115, `(-not $_.SourceLocation -in $MatchedInstallMedia.ADF_Name)`.
  `-not` applies to `$_.SourceLocation` first, giving `$false`, and `$false -in …` is false, so no
  "missing" entry is ever added.
- **What it leads to (from reading the code, not run):** `WPF_StartPage_ADFpath_Button_Check`
  sees no missing entries, says "The following Install Files will be used" and keeps the list.
  `Get-InstallRequirements` then gives the Boing Bags' OSFilestoInstall rows no file or
  InstallMedia, and `Write-OSInstallLines` stops with "Unexpected InstallMedia" part way through.
- **How it was shown:** `Test-MissingCdMedia.ps1` runs the imager's own `Compare-CDHashes` (and
  `Compare-ADFHashes` for 3.1) on an empty folder, and on a folder holding only the OS 3.9 CD.
- **Suggested fix:** `.where({ $_.SourceLocation -notin $MatchedInstallMedia.ADF_Name })`, and
  `$MatchedInstallMedia.Add(…)` instead of `+=`.
- **Status:** not reported.

## 21. Workbench 3.1 and 3.2 with the Standard icon set stop while writing OS files

- **Which version:** only in the new install code on upstream Development (commit 091f750, 15 December 2026). The released version (`main`, fb401d1) does this step another way and wasn't tested.
- **What happens:** with the Standard icon set, the install of Workbench 3.1 or 3.2 (also 3.2.2.1
  and 3.2.3, which use the same row) stops in `Write-OSInstallLines` with
  `Exception calling "ReadIcon" with "1" argument(s): "File is too small to be an Amiga icon."`
  No OS files after that point are written. GlowIcons and 3.9 are not affected.
- **Why:** the OSFilestoInstall rows for the default disk icon (`Install3_1` and `Install3_2`,
  DefaultIcons TRUE) give the SourcePath as `Update/Disk.info`, with a forward slash.
  `Write-OSInstallLines` indexes an ADF's files by `RelativeWindowsPathUnSanitised`, which uses
  backslashes (`Update\Disk.info`). The lookup finds nothing, so the bytes read are empty, and
  `ReadIcon` throws. Main.ps1 sets `$ErrorActionPreference = "Stop"`, and nothing between
  `Write-ImageCreation` and `Write-OSInstallLines` catches the error, so the run ends.
- **How it was shown:** `Get-InstalledOsFiles.ps1` runs the imager's own `Write-OSInstallLines`
  under `Stop` with the user's ADFs, for 3.1 and 3.2 with Standard icons. Both stop at line 135
  with the error above (written to `error.txt`). With `/` changed to `\` in those rows, both
  complete (3.1: 464 files; 3.2: 932 files).
- **Suggested fix:** in `Write-OSInstallLines`, look the file up with
  `$ListofFiles[$line.SourcePath.Replace('/', '\')]`. Leave the sheet as it is: the DiskIcons rows
  also say `Update/Disk.info`, and `Write-FoldersandIcons` line 76 finds the default icon by
  comparing that text with the SourcePath kept from the OSFilestoInstall row.
- **Status:** not reported.

## 22. Icon tool types marked "Modify" are never changed (HDToolBoxPi3, HDToolBoxPi4, DirectoryOpus)

- **Which version:** only in the new install code on upstream Development (commit 091f750, 15 December 2026). The released version (`main`, fb401d1) does this step another way: it exports the tool types with HST Amiga, changes them with `Get-ModifiedToolTypes` and imports them back, which looks right (read, not run). Cards made with released versions aren't affected.
- **What happens:** `HDToolBoxPi3.info` and `HDToolBoxPi4.info` keep
  `SCSI_DEVICE_NAME=scsi.device` instead of the Pi's SD card device
  (`brcm-sdhc.device` on a Pi 3, `brcm-emmc.device` on a Pi 4; not tried on an Amiga), which their
  `.info.txt` files in SupportingFiles.zip ask for. `DirectoryOpus.info` should have
  `(FORCEOPENXAD)` turned into `FORCEOPENXAD`; it uses the same code (read, not run).
  The "Replace" rows (Videocore, SD0, SMB0) aren't affected.
- **Why:** `Update-Infofiles.ps1` lines 52-56, the "Modify" branch:
  `Foreach ($IconLine in $icon.ToolTypes) { … $IconLine = (…) }`. Assigning to the loop variable
  doesn't change the list, so the icon is saved as it was.
- **How it was shown:** `Test-InfoFileChanges.ps1` runs the imager's own `Update-Infofiles` on
  `HDTools\HDToolbox.info` from the Workbench 3.1 Install disk, as `Tools\HDToolBoxPi3.info` and
  `Tools\HDToolBoxPi4.info`, with SupportingFiles.zip. Before and after, both have
  `SCSI_DEVICE_NAME=scsi.device | SCSI_MAX_ADDRESS=6 | SCSI_MAX_LUN=7 | XT_NAME=  XT  `.
- **Suggested fix:** change the list by position:
  `for ($i = 0; $i -lt $icon.ToolTypes.Count; $i++) { if ($HashTableforOldandNewToolTypes.ContainsKey($icon.ToolTypes[$i])) { $icon.ToolTypes[$i] = $HashTableforOldandNewToolTypes[$icon.ToolTypes[$i]] } }`
- **Status:** not reported.

## 23. Moving Directory Opus to another drive stops the install

- **Which version:** only in the new install code on upstream Development (commit 091f750, 15 December 2026). The released version (`main`, fb401d1) does this step another way: it finds each icon on its row's DrivetoInstall (read, not run).
- **What happens:** with Directory Opus moved off the System drive on the packages page (for
  example to `Work:Programs\DOpus`), the install stops in `Update-Infofiles` with
  "You cannot call a method on a null-valued expression." Moving it to another folder on System
  (for example `System:Apps\DOpus`) works.
- **Why:** `Get-InputFileCSV` moves the package's InfoFiles row (its DestinationPath and
  DrivetoInstall), but `Update-Infofiles.ps1` line 10 looks the icon up under
  `InterimAmigaDrives\System\<DestinationPath>`, ignoring DrivetoInstall. The moved icon isn't
  found, so `SupportingFiles.GetEntry("AmigaFiles")` returns nothing and line 23,
  `$File.GetBytes()`, fails. Main.ps1 sets `$ErrorActionPreference = "Stop"`, so the run ends.
  DirectoryOpus is the only InfoFiles row with UseCustomInstallPath TRUE.
- **How it was shown:** `Test-InfoFileChanges.ps1 -MoveTo Work:Programs\DOpus` (and
  `Work:Apps\DOpus`, `System:Apps\DOpus`) sets the move in the package table, lets the imager's
  `Get-InputFileCSV` move the PackagestoInstall and InfoFiles rows, puts the icon where the moved
  row says, and runs `Update-Infofiles`. Each move runs in its own PowerShell, because of issue 16.
- **Suggested fix:** line 10, use the row's drive:
  `Join-PathMulti $Script:Settings.InterimAmigaDrives $_.DrivetoInstall $_.DestinationPath -UseFullPath -ExtendedPrefix`.
- **Status:** not reported.

---

## 24. With Workbench 3.1 and 3.9, User-Startup ends with a line that stops the Startup-Sequence

- **Which version:** only in the new install code on upstream Development (commit 091f750, 15 December 2026). The released version (`main`, fb401d1) changes scripts with `Update-AmigaScripts.ps1`, which writes its own BEGIN and END comment for each change (read, not run).
- **What happens:** `Write-UpdatedAmigaScripts` puts each block of added lines between a
  "Lines added by Emu68 Imager v2.3 - BEGIN" comment and an END comment, but:
  - the END comment of every block except the last is written as
    `;Adding Lines from Emu68 Imager v2.3 - END`, and only if the *next* block is neither ARexx nor
    a Remove. So the block before a Remove or an ARexx block has no END comment, and an ARexx
    block followed by an AmigaDOS one would get a `;` comment, which isn't an ARexx comment (from
    reading; no current rows do this);
  - the last END comment, when the last script changed isn't ARexx, is
    `';Lines added by Emu68 Imager v2.3 - END`, with a stray `'` at the start. With Workbench 3.1
    and 3.9 the last script changed is `S:User-Startup`, so this is its last line on every
    install. (With 3.2 the last script is the ARexx MenuTools, whose END comment is right.)
    That line isn't a comment to AmigaDOS: in WinUAE on Kickstart 3.1, a User-Startup ending
    with it, run at FailAt 10, stops the Startup-Sequence that ran it. The 3.1 and 3.9
    Startup-Sequences the imager writes run User-Startup at FailAt 10 just before `C:LoadWB`, so
    from reading them `C:LoadWB` wouldn't be reached and Workbench wouldn't open.
- **Why:** `Write-UpdatedAmigaScripts.ps1` lines 19 and 20 test `$line`, the row that starts the
  next block, not the block being closed, and use different wording; line 59 has the extra `'`.
- **How it was shown:** `Get-ChangedScripts.ps1` runs the imager's own `Write-OSInstallLines` and
  `Write-UpdatedAmigaScripts` with real install media for 3.1, 3.2, 3.2 (GlowIcons, German),
  3.2.3 (GlowIcons, Czech) and 3.9, and copies the scripts written. The 3.1 and 3.9
  `S/User-Startup` end with the `'` line; the block added to the 3.2 `S/User-Startup` has no END comment.
- **How the boot was shown:** `Test-UserStartupQuoteLine.ps1` boots a small folder in WinUAE
  (Kickstart 3.1 40.063, the 3.1 `C:Execute` and `C:SetPatch`) whose Startup-Sequence runs
  `Execute S:User-Startup` at FailAt 10, then writes a line to a file. With the User-Startup
  ending in the `'` line, nothing after `Execute` ran; with the same line without the `'`, it did.
- **Not tested:** a whole 3.1 or 3.9 install booted, and Workbench 3.9's own Execute (the test
  used 3.1's).
- **v3:** every block ends with "Lines added by Emu68 Imager … - END" in its own comment style.
- **Suggested fix:** keep the flag with the block (`ScriptArexxFlag = $line.ScriptArexxFlag` in the
  `[PSCustomObject]` made on line 24), and when a block is closed (lines 19 and 53) test
  `$ScriptChange.ScriptArexxFlag` and `$ScriptChange.ModifyScriptAction`, adding
  `;Lines added by Emu68 Imager v… - END` or the `/*` … `*/` form. Remove the `'` on line 59.
- **Status:** not reported.

---

## 25. Scripts kept from the Workbench disks lose their non-English characters (minor)

- **Which version:** only in the new install code on upstream Development (commit 091f750, 15 December 2026). Not checked in the released version.
- **What happens:** a script that the install changes (Startup-Sequence, User-Startup, MenuTools)
  is read as UTF-8 and written back as ISO-8859-1, so any character above 127 becomes `?`. In the
  3.1 `S/Startup-Sequence`, the comment `; Amiga Forever Classic Support edition © Cloanto ® 1999`
  becomes `… ? Cloanto ? 1999`. Only that comment line is affected in the five setups tried.
- **Why:** `Write-OSInstallLines.ps1` lines 130 and 190 keep the script with
  `[System.Text.Encoding]::UTF8.GetString(...)`, but Amiga files are ISO-8859-1, and
  `Export-TextFile -Amiga` writes ISO-8859-1.
- **How it was shown:** `Get-ChangedScripts.ps1` (as for issue 24); the written 3.1 Startup-Sequence
  has `?` where the Workbench disk has © and ®.
- **Suggested fix:** in those two lines use
  `[System.Text.Encoding]::GetEncoding('iso-8859-1').GetString($UncompressedFileBytes)`.
- **Status:** not reported.

---

## 26. A misspelt folder in the icon tidying script (minor)

- **Which version:** released (`origin/main`, `Write-AmigaFilestoInterimDrive.ps1` line 821) and
  upstream Development (`Write-IconCleanScript.ps1` line 16).
- **What happens:** `S/OneTimeRunWB/IconClean` has `C:iconclean SYS:WBSstartup/Disabled ...`, with
  an extra `s`. The folder doesn't exist, so the line does nothing. The script carries on, and the
  icons in `WBStartup/Disabled` are still tidied, by the earlier line for the whole system drive.
- **Why:** a typing mistake.
- **How it was shown:** `Test-IconCleanPath.ps1` in WinUAE (Kickstart 3.1 40.063, IconLib 46.4):
  IconClean returns 0 for the misspelt folder and the line after it runs; without `QUIET`, cleaning
  `SYS:` with `-r` reports `Cleaning: ...WBStartup/Disabled`.
- **Suggested fix:** write `SYS:WBStartup/Disabled`, or drop the line.
- **Status:** not reported. v3 spells it right.

---

## 27. The one-time Workbench scripts don't get their FailAt 21 (minor)

- **Which version:** `AmigaFiles/System/WBStartup/OnetimeRunWB` in the `SupportingFiles.zip` that
  the imager downloads. The zip isn't tied to one imager version.
- **What happens:** `FailAt 21` is written to `T:RunTimeScript`, but the list of scripts is written
  to and run from `T:RunTimeScriptWB`, so the scripts run at the default FailAt 10. A script that
  returns 10 or more would stop the ones after it.
- **Why:** the two names differ. `S/Startup-Sequence_OneTimeRun` uses `T:RunTimeScript` for both.
- **How it was shown:** by reading the file. It has not been run.
- **Suggested fix:** use `T:RunTimeScriptWB` in the `ECHO >T:RunTimeScript "FAILAT 21"` line.
- **Status:** not reported.

---

## 28. Without a Workbench install, the Kickstart ROM isn't put on the boot partition

- **Which version:** only in the new install code on upstream Development (commit 091f750, 15
  December 2026). The released version copies it.
- **What happens:** with "Emu68 install only" (Install OS files off), a Kickstart still has to be
  found, and `config.txt` names it, but the file is never copied to the boot partition.
- **Why:** `Write-ImageCreation.ps1` only calls `Write-KickstartRoms` inside
  `if ($Script:GUIActions.InstallOSFiles -eq $true)`. Nothing else copies the ROM
  (`Copy-EMU68BootFiles` is never called).
- **How it was shown:** by reading the code. A run has not been tried.
- **Suggested fix:** move the `Write-KickstartRoms` task outside that `if`; the function already
  checks `InstallOSFiles` before it fills `Devs/Kickstarts`.
- **Status:** not reported. v3 always copies it.

---

## 29. The run isn't blocked when only WHDLoad ROMs are found

- **Which version:** released and upstream Development.
- **What happens:** if the folder has no Kickstart for the chosen Workbench but does have a ROM
  WHDLoad uses (for example only the A600 3.1 ROM), Check says "No Kickstart found", but the run
  is still allowed. From reading `Write-ConfigTXT.ps1`, `config.txt` would then name no ROM.
- **Why:** `Check-ProcessingImage.Ps1` only tests that `FoundKickstarttoUse` isn't empty, and the
  Check button leaves the WHDLoad ROMs in it.
- **How it was shown:** `Get-FoundKickstarts.ps1` runs `Compare-KickstartHashes` on made-up ROM
  files and a made-up table: the list isn't empty and has no entry with a Workbench version. The
  install itself has not been run.
- **Suggested fix:** in `Check-ProcessingImage.Ps1` test
  `$Script:GUIActions.FoundKickstarttoUse | Where-Object { $_.KickstartVersion }`.
- **Status:** not reported. v3 requires a ROM to start from.

---

## 30. With Workbench 3.1 and 3.9, any archive named "Picasso" is taken as the full Picasso96

- **Which version:** only in upstream Development (`Confirm-UserFiles.ps1`). The released version
  looks for `Picasso96-3.` in the file name.
- **What happens:** with 3.1 or 3.9 chosen, any `.lha` in `UserFiles/ExistingApplications` with
  "Picasso" in its name is accepted as the user's full Picasso96, including the shareware
  `Picasso96.lha` and an unrelated archive renamed to `Picasso.lha`. From reading the code, the
  install would then write the full version's screen mode settings, while 3.1 and 3.9 get the
  shareware Picasso96.
- **Why:** the "Picasso96 - Full" rows are only for 3.2.x, so `Get-InputFileCSV` returns none, and
  the loop that looks for missing files has nothing to miss.
- **How it was shown:** `Get-FoundUserFiles.ps1` with `-Kickstart 3.1` and `3.9`; the shareware archive is rejected with
  3.2.3, and the renamed one with 3.2. The install and its effect on the Amiga have not been tried.
- **Suggested fix:** return nothing from `Confirm-UserFiles -Picasso96` when `$P96UserFiles` is empty.
- **Status:** not reported. v3 doesn't accept a full Picasso96 where there are no rows for it.

---

## 31. "Import files" opens the install media folder, not the import folder

- **Which version:** released and upstream Development.
- **What happens:** from reading `WPF_DP_Button_ImportFiles.ps1`, the folder chooser for importing
  files to a partition starts in `UserFiles/InstallMedia`. The imager also makes
  `UserFiles/ImportFiles`, and nothing opens it.
- **Why:** the script passes `DefaultInstallMediaLocation` to `Get-FolderPath`; nothing uses
  `DefaultImportLocation` except the script that makes the folders.
- **How it was shown:** read only, not run.
- **Suggested fix:** pass `$Script:Settings.DefaultImportLocation` instead.
- **Status:** not reported. v3 starts in `UserFiles/ImportFiles`.
