# Settings checklist

Every setting the current imager saves in a `.e68` settings file (from
`Assets/Functions/LoadandSaveSettings/Get-SettingsDataforSave .ps1`), and where it lives in v3.
v3 must be able to load and save all of them, so a file saved by the current imager loads
in v3 and the other way round.

"?" means the mapping still needs confirming against the current code.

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
| Languages | 2 Software | Select Language(s) ? (where it's saved still to check) |
| ScreenModetoUse, ScreenModetoUseFriendlyName | 3 Display & Pi | Select ScreenMode for Raspberry Pi |
| CustomScreenMode_Width/Height/Framerate/Aspect/Margins/Interlace/RB | 3 Display & Pi | Custom Resolution window |
| ScreenModeType | 3 Display & Pi | Workbench Output: Native / RTG ? |
| ScreenModetoUseWB, ScreenModeWBColourDepth | 3 Display & Pi | Select ScreenMode for Workbench, Colours slider |
| WorkbenchBackDropEnabled | 3 Display & Pi | Backdrop |
| P96 resolutions | 3 Display & Pi | Customise P96 Resolutions ? (where it's saved still to check) |
| UnicamEnabled, UnicamStartonBoot, UnicamScalingType, UnicamAspectRatio, UnicamSizeX/Y, UnicamOffsetX/Y, UnicamPhase, UnicamBParameter, UnicamCParameter, UnicamScanLinesLaced, UnicamScanLinesNonLaced | 3 Display & Pi | Enable Unicam, Unicam Settings window |
| SDLowSpeed | 3 Display & Pi | Enable Low Speed Option (SD Extenders) |
| EnableBupTest | 3 Display & Pi | Enable Buptest on First Boot |
| SCSIDeviceDisabled | 3 Display & Pi | Disable scsi.device |
| AgnusType | 3 Display & Pi | Force Agnus Type: NTSC / PAL |
| DMAEnabled, IRQEnabled | 3 Display & Pi | Enable DMA, Enable IRQ |
| SDOverClock, SDOverClockSpeed | 3 Display & Pi | SD Speed |
| DiskType | 4 Disk layout | Disk Type |
| InstallType | 4 Disk layout | Simple / Advanced mode ? |
| GPTMBR header and partition details | 4 Disk layout | MBR/GPT disk bar and partition fields |
| RDB header and partition details | 4 Disk layout | Amiga disk bar and partition fields (DosType, Mask, Buffers, MaxTransfer, Priority, Bootable, Mountable, names) |
| OutputType, OutputPath | 4 Disk layout (shown again in 5) | Select Physical vs Image for Output, Select Media to Use, image location and size |
| DeleteAllDownloadedFiles | Tool settings | Delete Existing Downloaded Files |
| RunParallel | Tool settings | Download Files in Parallel |
