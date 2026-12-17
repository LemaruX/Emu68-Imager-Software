# Emu68 Imager v3: notes for coding agents

v3 is a rewrite of Emu68 Imager in C# (.NET 10) with Avalonia 12 and CommunityToolkit.Mvvm.
It runs on Windows, macOS and Linux. The current imager (PowerShell 5.1 + WPF) is in the
same repository, outside `v3/`. Leave it unchanged unless the task is about it.

## Layout

- `src/Emu68Imager.Core`: rules and data, no UI. `Settings` (the `.e68` file), `InputData`
  (the input data spreadsheet and its built-in snapshot), `Display`, `Disk`.
- `src/Emu68Imager.App`: the Avalonia app. `ViewModels` (one per wizard step), `Views/Pages`,
  `Controls/PartitionBar.cs`, `Styles/AppStyles.axaml`.
- `tests/Emu68Imager.Core.Tests`, `tests/Emu68Imager.App.Tests` (xUnit; the App tests use
  Avalonia.Headless, including a layout test that opens every step at three window widths).
- `docs/SETTINGS-CHECKLIST.md`: every setting of the current imager and where v3 handles it.
- CI: `.github/workflows/v3-build.yml` runs the tests and builds previews for each platform.

## Commands (run in `v3/`)

```
dotnet build Emu68Imager.slnx
dotnet test Emu68Imager.slnx
dotnet run --project src/Emu68Imager.App
dotnet publish src/Emu68Imager.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o <folder>
```

## Rules

- **The current imager is the specification.** Take every rule, default, limit and message
  from its code (`Assets/Functions`, `Assets/UIActions`) or from the input data sheet, and
  name the PowerShell function in a comment. Don't write rules from memory. Where v3 does
  something differently on purpose, say so in a comment. Report a bug in the current imager
  only once it has been shown to happen, for example by running its code or testing on hardware.
  Log every such bug in `docs/ORIGINAL-IMAGER-ISSUES.md`, with how it was shown and its status,
  and keep the test script in `docs/original-imager-tests`. They are reported together.
- **Settings files must pass between the two imagers unchanged.** Loading a `.e68` file and
  saving it again must give the same bytes (UTF-16 LE with BOM, CRLF, `;` fields, empty tables
  written as `NOTAVAILABLE`). The fixtures in `tests/Emu68Imager.Core.Tests/Settings/Fixtures`
  were made by the current imager's own save code (`Make-Fixtures.ps1`). Keep every column v3
  doesn't use, so it can be written back.
- **Options come from the input data sheet**, through `InputDataStore.Current`, not from hard-coded lists.
- **Disk writing uses the Hst.Imager.Core NuGet package** in the app, not the hst.imager.exe
  program the current imager runs.
- **Rules go in Core and get tests.** View models only connect Core to the page. A view model
  asks the user through `IUserDialogs`, so tests can give the answers. Tests use
  `InputDataSheet.LoadSnapshot()` and `TestDisks`, never the real disks of the computer running them.
- **Disk layout:** one page, no Simple/Advanced mode. Never offer the disk the computer runs
  from, or the one the imager runs from. Sizes are typed as a number plus a unit chosen from
  TiB/GiB/MiB/KiB/B, as in the current imager. Agreed changes from the current imager: an
  ID 76/Amiga partition can shrink below its Amiga partitions (the last one gives up space
  first), the last Amiga partition grows with it when it reached the end, and growing a
  partition into the next one pushes that one if it may move.
- **Unicam (agreed change):** unticking Enable scan lines clears both scan line values, so none
  are saved or written (the current imager only hides them). Scan line values follow Emu68's
  scale, labelled "0 (strongest)" to "4 (none)", and start at 4 when ticked (the current imager
  starts at 0). Scan lines are offered for every Emu68 version, as in the current imager. The
  C790 warning shows only after C790 is chosen on an Emu68 version that can't use it.
- **Disk writing:** `Core/Disk/Writing`. `DiskWritePlan` makes the current imager's HST Imager
  steps in its order (Get-NewDiskorImageCommands, Initialize-GPTMBRDisk,
  Get-DiskStructurestoMBRGPTDiskorImageCommands, Get-CopyFilestoDiskCommands); `HstDiskWriter`
  runs them with Hst.Imager.Core. It differs from the original only where the original's
  commands fail (docs/ORIGINAL-IMAGER-ISSUES.md items 11 and 12): GPT partitions get a name and a
  format type, and partitions are numbered by their place on the disk. Amiga file systems
  (pfs3aio) are downloaded, never committed; the tests fetch them from Aminet with the sheet's
  MD5s into a cache outside the repo.
- **Boot files:** `Core/Boot/BootFiles` makes config.txt and cmdline.txt as Get-ConfigTXT and
  Get-CmdlineTXT do. The tests compare them byte for byte with files the original's own functions
  made (docs/original-imager-tests/New-BootFileFixtures.ps1); rerun that script if a template or
  the sheet changes. When Enable Buptest is ticked, both config.txt and cmdline.txt get the bus
  test and the .bak copies don't; the original gets cmdline.txt the wrong way round (issue 13).
- **Screen mode files:** `Core/Display/ScreenModeFiles` and `P96SettingsFile` make the files
  Write-ScreenModes does. Tests compare them with files made by the original's own functions
  (docs/original-imager-tests/New-ScreenModeFixtures.ps1). Two deliberate differences: the RTG
  mode number adds 0x303, not 3 (issue 3), and with RTG the native ScreenMode.prefs has a size and
  depth (issue 14). Used by the install (`InstallBuilder` calls `ScreenModeInstaller`).
- **Wi-Fi settings:** `Core/Network/WirelessPrefs` makes wireless.prefs, tested against files from
  the original (docs/original-imager-tests/New-WirelessPrefsFixtures.ps1). Used by the install (`WirelessInstaller`).
- **Packages to install:** `PackageCatalog.ToInstall` gives every listed package with whether it
  is installed, as Get-PackagestoInstall does; tests compare it with lists the original made
  (docs/original-imager-tests/New-PackageFixtures.ps1). Later steps must use only the selected
  ones (issue 15). Used by the install.
- **Package files:** `PackageFiles.For` lists each package's files (PackagestoInstall) with the
  user's moves applied; tested against the original (New-PackageFileFixtures.ps1, which needs the
  saved full sheet, as the snapshot doesn't have that table). Unlike the original it never changes
  the loaded table (issue 16). `PackageFiles.Folders` lists the folders to make (FoldersToAdd and
  the levels of moved packages' new folders), only for installed packages (issue 15) and moving
  with the package (issue 17); tested against the original where they agree
  (New-PackageFolderFixtures.ps1).
- **Archives:** `Core/Archives/Original` holds the current imager's LHA, LZX and ZIP readers, copied
  unchanged from its `Assets/Functions/CSharp/*.ps1` (MIT, mja65; licence beside them). Don't edit
  them; `PackageArchive` wraps them and turns the input data's "\" paths into "/" on macOS and
  Linux. On Windows both gave identical names and bytes for all 102 package archives
  (docs/original-imager-tests/Get-ArchiveListing.ps1). If the current imager changes a reader, copy
  it again. The ADF, CD (ISO 9660) and icon readers (`AdfEngine.cs`, `IsoExtractor.cs`,
  `AmigaIconEngine.cs`) were copied the same way and gave identical results on 340 ADFs and 3 CDs:
  32,125 files, with every `.Z` decompressed and every icon read and saved again
  (Get-OsMediaListing.ps1). The test media are the user's own copyrighted disks: never commit them.
- **Installing package files:** `Core/Install`: `PackageInstaller.Sources` decides which archive
  each file comes from (Get-InstallRequirements), and `Install` writes them into `InterimDrives`
  (Write-PackageInstallLines), "*" paths matched as PowerShell's -like (`Wildcard`). On all the
  downloaded packages it writes the same files, names and bytes as the original
  (Get-InstalledPackageFiles.ps1; compared with a scratch tool, for 3.2.3 and 3.1), except
  config.txt and cmdline.txt, which BootFiles' own tests cover. Deliberate differences: a fixed
  order (downloads, then local files), cmdline.txt's bus test the right way round (issue 13), and
  a download that isn't an archive (genet.device) is copied instead of stopping (issue 19).
  Not yet: the user's Roadshow, Miami and Picasso96 files, and the local archives folder (the
  caller passes `LocalSource`s).
- **Install media:** `InstallMediaFinder` lists what the chosen Workbench needs (Get-OSSources)
  and finds it in a folder: ADFs by MD5 (Compare-ADFHashes; lowest Sequence wins), and for 3.9 the
  CD by its files and the Boing Bags by MD5 (Compare-CDHashes). 3.2.3 is ADFs too. Same results as
  the original on the user's media for six setups (Get-InstallMediaResults.ps1), except that
  missing CD media are listed (issue 20). The OS page uses it with the real folders.
- **Installing Workbench:** `OsInstaller.Files` picks the OSFilestoInstall rows and `Install`
  writes them from the found media (Write-OSInstallLines): ADF files (.Z unpacked), CD files in
  one batch at the end, Boing Bag files from the zip inside the .lha; protection bits go into
  `_UAEFSDB.___` (`InterimDrives.SetProtection`), WBConfig.prefs gets the backdrop byte. Default
  icons, icons to change and scripts are handed back for later steps. With the original's row
  order it writes byte-identical files, icons and scripts to the original for 3.1, 3.2 (Standard
  and GlowIcons + German), 3.2.3 (GlowIcons + Czech) and 3.9 on the user's media
  (Get-InstalledOsFiles.ps1). Deliberate differences: `Update/Disk.info` is found (the original
  stops there with Standard icons on 3.1 and 3.2, issue 21), and rows keep the input data's order
  (the original's sort isn't stable; only folder spelling and `_UAEFSDB.___` record order differ).
- **Folders and icons:** `FolderIcons.Write` (Write-FoldersandIcons) makes the package folders and
  writes the drive and drawer icons from the default icons, picked by the DiskIcons table; disk
  icons go down a column from (15, 4) and wrap at the Workbench screen height. Same files, byte
  for byte, as the original for the five Workbench setups above on an MBR and a GPT layout (two
  Amiga hosts, extra FAT32 partitions, imported files, folders with and without icons; MBR at a
  256-line screen so the icons wrap) with Get-FolderIcons.ps1. That script gives the original its
  partitions in the order read from Get-AllGUIPartitionBoundaries (it needs the WPF window): FAT32
  in disk order (GPT: System, then Data), Amiga hosts by name (`..._MBR_10` before `..._MBR_2`),
  each left to right. The caller makes each drive's folder first, as Add-InterimDriveFolders does.
- **Changing icons:** `IconChanges.Write` (Update-Infofiles) changes the icons OsInstaller and
  PackageInstaller kept, by their InfoFiles rows (`PackageFiles.InfoFileChanges`, moved with
  their package), with the OldValue;NewValue files in SupportingFiles.zip, and writes them. Same
  icons as the original with its "Modify" fixed, for the five Workbench setups
  (Get-ChangedIcons.ps1). Deliberate differences: "Modify" works (issue 22: HDToolBoxPi3/Pi4 get
  the Pi's SD device, Directory Opus FORCEOPENXAD), and icons are found on their row's drive, so
  moving Directory Opus off System works (issue 23). The caller passes the Workbench icons first,
  then the packages', as the original lists them.
- **Screen modes:** `ScreenModeInstaller.Write` (Write-ScreenModes) puts `ScreenModeFiles.Build`'s
  files on the System drive, after the Workbench and package files, replacing any copies they
  brought. The bytes are checked against the original in `ScreenModeFilesTests` (with issues 3
  and 14 fixed).
- **Changing scripts:** `ScriptEditor.Write` (Write-UpdatedAmigaScripts) applies the ScriptModify
  rows (`PackageFiles.ScriptChanges`) to the scripts OsInstaller kept, then writes the
  FileContentsModifyPath scripts (`PackageFiles.PathScripts`) with [PATH] as the package's
  folder. Same lines as the original for the five Workbench setups, with IBrowse moved to Work
  in two (Get-ChangedScripts.ps1). Deliberate differences: every added block gets its own END
  comment (issue 24), kept scripts are read as ISO-8859-1 (issue 25), and rows that sort the same
  keep sheet order (only the order of the User-Startup blocks differs).
- **Wi-Fi settings:** `WirelessInstaller.Write` (Write-WirelessPrefs) writes `WirelessPrefs.Build`'s
  file to `System:Prefs/Env-Archive/Sys/wireless.prefs` when the network name and password are
  both filled in. The bytes are checked against the original in `WirelessPrefsTests`.
- **Icon tidying:** `IconCleanInstaller.Write` (Write-IconCleanScript) writes the script that runs
  IconClean on the Amiga's first start, from the Amiga partitions' volume names.
- **Kickstart ROMs:** `KickstartFinder.Find` (Compare-KickstartHashes) finds them by checksum;
  don't run an install unless `KickstartSearch.Main` is set. `KickstartInstaller.Write`
  (Write-KickstartRoms) copies them. The custom Kickstart (Capitoline) isn't made yet.
- **Writing (Review page):** the pages save into a new settings file (`MainViewModel.CurrentSettings`),
  and `InstallSetup.FromSettings` turns that into an `InstallRequest`, searching the folders as the
  current imager does when Run is pressed. `InstallBuilder.Checks` gives the problems with the page
  to fix them on. `InstallRunner.WriteImageAsync` then fetches PFS3, downloads, prepares and writes
  the image. The Picasso96 resolutions and the Unicam device aren't in settings files, so the page
  passes them in. The custom Kickstart is refused for now.
- **Physical disks:** `DiskWritePlan.ForDisk` adds the original's wipe (a blank 5 MiB Clean.vhd
  written to the start of the disk) before the same steps as an image. Only those steps need
  administrator rights, so `InstallRunner.WriteDiskAsync` prepares everything as the user and hands
  a `DiskJob` (the steps and the disk) to a runner: `DiskJob.RunHere` when the app is elevated,
  otherwise `ElevatedDiskJob`, which starts the app again elevated as `--disk-job <folder>`
  (runas / pkexec / osascript, as HST Imager's own app does) and talks to it through files in
  Temp/DiskJob (`DiskJobWorker`). The disk is checked against `TargetDisks.List` (same path, model
  and size) before preparing and again just before writing. The user agrees to the erase first.
- **Folders:** `AppFolders` keeps the current imager's layout (UserFiles, Settings, Temp, Logs)
  beside the program, or in Documents/Emu68 Imager where the program's folder can't be written to
  or is inside a macOS app. Downloads go in Temp/WebPackagesDownload and are kept; the partition
  folders (`InstallBuilder`'s WorkFolder) go in Temp/InterimAmigaDrives. Startup makes missing
  folders and clears temporary files. preferences.txt and the downloaded spreadsheet live there too.
- **The user's own files:** `UserFiles.Find…` (Confirm-UserFiles) look for full Roadshow, Picasso96
  and Miami; `UserFiles.LocalSources` (Get-PackageLocalList) lists what isn't downloaded. The
  Roadshow-Demo.lha is built in (`Shipped/`); `ShippedArchives.WriteTo` writes it out for them.
- **Running the steps:** `InstallBuilder.Build` (Write-ImageCreation) takes an `InstallRequest`
  and fills one folder per partition for `DiskWritePlan`; download `InstallBuilder.Downloads`
  first, and show `InstallBuilder.Problems` instead of starting.
- **Downloads:** `Core/Downloads` lists, finds, fetches and checks the files the packages come from
  (PackageSources). "Download Files in Parallel" (RunParallel) means 2 to 10 at once, 4 to start with; the
  number is kept in `AppPreferences`, never in the .e68 file.
  Tests use a pretend web server.
  A failed file doesn't stop the rest; DownloadFailedException lists them all. The run screen (not
  built) should show one message: what failed and why, that nothing has been written to the card,
  and **Try again** (just the failures) or **Stop**. No "skip": the files are all needed.
- **Test files:** the root .gitignore matches `*.user`; v3/.gitignore lets the fixtures through.
  After pushing, check the GitHub build: tests run on Linux there.
- **Layout test:** when you add controls to a page, show them in `LayoutTests.ShowEverything` so
  the overflow check covers them.
- **Writing:** comments and UI text in plain English, in full sentences, with no jargon a user
  wouldn't know.

## Git

- Work on branch `v3` of the fork. Upstream (`mja65/Emu68-Imager-Software`) only ever gets
  pull requests, and the maintainer decides whether to merge them. Never push, merge or approve there.
- PR descriptions don't carry a "Generated with" line.
