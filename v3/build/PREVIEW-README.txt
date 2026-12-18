Emu68 Imager v3 - test preview
==============================

This is an early test build of the new Emu68 Imager. It is a rewrite of the current imager
that runs on Windows, macOS and Linux.

It can make an image file (.img or .vhd) or write straight to an SD card or USB disk.
Writing to a disk erases everything on it. The imager asks you to agree first, then asks for
administrator rights (on Windows the usual "allow this app to make changes" prompt; on Linux
and macOS your password). Please try writing only to a card or stick that holds nothing you
need. On Windows, images and a written USB stick have been tried in WinUAE and boot there.

Running it
----------
- Windows: unzip it and run Emu68Imager.exe. The build is not signed, so Windows may show a
  SmartScreen warning: click "More info" and then "Run anyway".
- macOS (Apple silicon): unpack the .tar.gz. Run "Emu68 Imager" (the app). It is not signed, so
  macOS may block it the first time. If it does, allow it under System Settings > Privacy &
  Security. Your folders (see below) are made in "Emu68 Imager" inside your Documents folder,
  not inside the app.
- Linux: unpack the .tar.gz and run Emu68Imager. To add it to your application menu with its
  icon, run ./install-desktop-entry.sh once from the unpacked folder.

An internet connection is needed: the imager downloads its data sheet when it starts (it keeps
the last copy), and the files it installs when you press Write.

What we would like you to try
-----------------------------
- Go through the five pages and change things: Amiga OS, Software, Display & Pi, Disk
  layout, and Review & write.
- Load a settings file saved by the current imager (.e68). Check that your choices appear on
  the right pages. Then save it again.
- Try the Disk layout page: pick a disk, add, resize, move and delete partitions, and change
  the sizes and units.
- On the Review page, read "Before you start" and the summary. Check they match your choices
  and what the current imager shows before it runs.
- Write an image file, and if you can, a spare card or stick. Say whether it boots.
- Resize the window and try different screen sizes and scaling.
- Tell us about anything that looks wrong or confusing, anything cut off, or anything that
  works differently from the current imager. Please give a screenshot and say which system
  you are on. Each write also makes a log file in the Logs folder: please attach it if
  something fails.

What is done
------------
- All five pages, with the same choices and rules as the current imager.
- Loading and saving the current imager's settings files (.e68).
- Disk layout: MBR and GPT, the Amiga partitions inside them, and sizes in any unit.
- Review & write: the choices, notes to read before you start, and Write, which downloads
  what is needed and makes the image file or writes the disk, with a moving bar, the stage
  and the time, a pop-up when it ends, and a log file.
- Your own Roadshow, Miami and Picasso96 files are used when found.
- Checking for a newer release at start-up, and the date of the input data at the bottom.

What is still to do
-------------------
- Shelved for now: the custom Kickstart (adding USB to the Kickstart; untick it on the Software page), and
  Raspberry Pi RTG screen modes other than 32-bit (the list only has the 32-bit ones, as in the current imager).
- Not tried yet:
  - booting a card written by this preview on a real Raspberry Pi and Amiga;
  - your own purchased Roadshow, Miami and Picasso96 files (found and installed by tested code,
    but not tried with the real files);
  - everything on macOS and Linux, including the administrator prompt and the app icons.
- "Documentation" and "Report an issue" at the bottom left do nothing yet. (The Options window works:
  open the logs and other folders, a detailed log for bug reports, keeping only the newest logs,
  and checking for updates and new input data.)
- The bar while writing moves but does not show a percentage.
- Amiga partitions are always PFS3, as in the current imager.

Where your files go
-------------------
- Windows and Linux: the download comes with the UserFiles folders the imager looks in. Put
  your Kickstart ROMs in UserFiles/Kickstarts, your Workbench install disks in
  UserFiles/InstallMedia, and your own Roadshow, Miami and Picasso96 files in
  UserFiles/ExistingApplications. The Browse buttons in the imager can point somewhere else.
- On first start the imager makes any other folder it needs, next to the program, as the
  current imager does: ImportFiles, SavedOutputImages and FileSystems (inside UserFiles),
  Settings, Temp and Logs.
- macOS: the program is inside the app, so the imager makes all of these in "Emu68 Imager"
  inside your Documents folder on first start. The same happens on any system where the
  program's own folder can't be written to.
