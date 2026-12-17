# Settings checklist

Every setting the current imager saves in a `.e68` settings file (from
`Assets/Functions/LoadandSaveSettings/Get-SettingsDataforSave .ps1`), and where it lives in v3.
v3 must be able to load and save all of them, so a file saved by the current imager loads
in v3 and the other way round.

"?" means the mapping still needs confirming against the current code.

v3 reads and writes the file in `src/Emu68Imager.Core/Settings`. The tests compare it byte for
byte with files saved by the current imager's own save code (`tests/Emu68Imager.Core.Tests/Settings/Fixtures`).
Values the current imager stores: AHIVersion `4.18`/`6.0`/empty, MUIVersion `3.8`/`5.0`,
PoseidonVersion `4.x`/`6.x`, ScreenModeType `Native`/`RTG`, AgnusType empty/`NTSC`/`PAL`,
UnicamScalingType `Integer`/`Smooth`, SDOverClockSpeed 30 to 100 in steps of 10,
ScreenModeWBColourDepth in bits (limited by the Workbench mode; see below), DiskType `MBR`/`GPT`, OutputType `Disk`/`Image`.
CustomScreenMode_Margins `Disabled`/`Enabled`, CustomScreenMode_Interlace `Progressive`/`Interlace`,
CustomScreenMode_RB `Normal`/`Reduced`, CustomScreenMode_Aspect `4:3`/`14:9`/`16:9`/`5:4`/`16:10`/`15:9`.

Screen modes come from the input data's ScreenModes and ScreenModesWB tables (a copy is in
`src/Emu68Imager.Core/InputData/snapshot.txt` until v3 downloads the sheet). Native Workbench
modes allow depths up to their MaxDepthAGA, and each depth shows which chipsets (from
MaxDepthOCS/MaxDepthECS) can display it. RTG modes must fit inside the Pi screen mode. Their
depth is fixed at the sheet's DefaultDepth (24), as in the current imager, which turns its depth
slider off for RTG: in Picasso96 the depth comes with the screen mode (one mode per resolution
and depth, no separate depth setting), and the RTG rows are the 32bit BGRA modes, which open
24 deep. A depth other than 24 in a loaded file becomes 24, with a warning.

| Setting | v3 step | Current control |
|---|---|---|
| KickstartVersiontoUse, KickstartVersiontoUseFriendlyName | 1 Amiga OS | Select OS Version |
| OSInstallMediaType | 1 Amiga OS | (follows the OS version) ? |
| Emu68VersionType | 1 Amiga OS | Select Emu68 Version |
| InstallOSFiles | 1 Amiga OS | Install Workbench (untick for Emu68 boot files only) |
| ROMLocation, FoundKickstarttoUseDetails | 1 Amiga OS | Kickstart Folder + Check |
| InstallMediaLocation, FoundInstallMediatoUseDetails | 1 Amiga OS | Install Media Folder + Check |
| SelectedIconSet, AvailableIconSetsUserSelectedDetails | 2 Software | Select Icon Set |
| AHIVersion | 2 Software | AHI Version: None / 4.x / 6.x |
| MUIVersion | 2 Software | MUI Version: 3.8 / 5.0 |
| NetworkStack, SSID, WifiPassword | 2 Software | TCP/IP Stack, SSID, Wifi Password |
| EnableUSBStack, PoseidonVersion | 2 Software | Enable USB Stack; Poseidon 4.5 / Neptune 6.x |
| CreateCustomKickstart | 2 Software | Add USB and associated drivers to Kickstart ROM ? |
| DefaultPackagesSelected, AvailablePackagesUserSelectedDetails | 2 Software | Package selection page, install drive and path per package |
| Languages | 2 Software | Select Language(s); saved on its own `LanguagesDetails` line |
| ScreenModetoUse, ScreenModetoUseFriendlyName | 3 Display & Pi | Select ScreenMode for Raspberry Pi |
| CustomScreenMode_Width/Height/Framerate/Aspect/Margins/Interlace/RB | 3 Display & Pi | Custom Resolution window |
| ScreenModeType | 3 Display & Pi | Workbench Output: Native / RTG ? |
| ScreenModetoUseWB, ScreenModeWBColourDepth | 3 Display & Pi | Select ScreenMode for Workbench, Colours slider |
| WorkbenchBackDropEnabled | 3 Display & Pi | Backdrop |
| P96 resolutions | 3 Display & Pi | Customise P96 Resolutions; not saved in the settings file |
| UnicamEnabled, UnicamStartonBoot, UnicamScalingType, UnicamAspectRatio, UnicamSizeX/Y, UnicamOffsetX/Y, UnicamPhase, UnicamBParameter, UnicamCParameter, UnicamScanLinesLaced, UnicamScanLinesNonLaced | 3 Display & Pi | Enable Unicam, Unicam Settings window |
| SDLowSpeed | 3 Display & Pi | Enable Low Speed Option (SD Extenders) |
| EnableBupTest | 3 Display & Pi | Enable Buptest on First Boot |
| SCSIDeviceDisabled | 3 Display & Pi | Disable scsi.device |
| AgnusType | 3 Display & Pi | Force Agnus Type: NTSC / PAL |
| DMAEnabled, IRQEnabled | 3 Display & Pi | Enable DMA, Enable IRQ |
| SDOverClock, SDOverClockSpeed | 3 Display & Pi | SD Speed |
| DiskType | 4 Disk layout | Disk Type |
| InstallType | (none) | Always `PiStorm`; kept as it is |
| GPTMBR header and partition details | 4 Disk layout | MBR/GPT disk bar and partition fields. Not shown yet: kept from the loaded file and saved back unchanged |
| RDB header and partition details (not shown yet, kept as loaded) | 4 Disk layout | Amiga disk bar and partition fields (DosType, Mask, Buffers, MaxTransfer, Priority, Bootable, Mountable, names) |
| OutputType, OutputPath | 4 Disk layout (shown again in 5) | Select Physical vs Image for Output, Select Media to Use, image location and size |
| DeleteAllDownloadedFiles | 5 Review & write ("Delete existing downloaded files before starting") | Delete Existing Downloaded Files |
| RunParallel | 5 Review & write | Download Files in Parallel (how many at once is a preference of this computer, not in the file) |

## Input data and P96 resolutions

- The input data spreadsheet is downloaded in the background at start and saved to
  `%LOCALAPPDATA%\Emu68 Imager\input-data.tsv`. The next start uses the saved copy; with no saved
  copy a built-in copy of the small tables (`InputData/snapshot.txt`) is used. A download that
  isn't a real sheet (e.g. a sign-in page) is never saved over a good copy.
- The Amiga OS, Software and Display pages read their choices from it. MUI, network stack and USB
  stack follow the Emu68 version, as in the current imager; a stable release has no USB stack.
- The package list follows the Workbench version, Emu68 version, network stack and USB choices
  (`Core/InputData/PackageCatalog.cs`). A new settings file gets a row for every package; a loaded
  file keeps its rows and has the ones shown updated.
- The Roadshow, Miami and Picasso96 "full" versions are used when the user supplies files
  (`UserFiles`), and an Emu68 version change resets SCSI/DMA/IRQ, Agnus, SD speed, Unicam and
  the rest (`DisplayViewModel.ApplyEmu68`, `SoftwareViewModel.RefreshVersionChoices`). Unlike the
  current imager, a network stack that is still offered is kept when the Emu68 version changes.
- Review & write shows the notes the current imager's Run window shows (`Core/Install/PreRunInfo.cs`)
  and its longer list of choices.
- "Customise P96 resolutions" (RTG only) works like the current imager's P96 Resolution Manager:
  57 presets selected to start, add presets or your own size (320x200 to 8192x8192), the Workbench
  screen mode's resolution can't be removed, at least one must stay. Like the current imager, the
  list isn't saved in .e68 files. RTG Workbench modes are limited to the included resolutions.

