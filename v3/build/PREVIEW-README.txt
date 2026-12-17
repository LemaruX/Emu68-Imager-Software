Emu68 Imager v3 - test preview
==============================

This is an early test build of the new Emu68 Imager. It is a rewrite of the current imager
that runs on Windows, macOS and Linux.

It can now make an image file (.img or .vhd), but it can't write to an SD card or USB disk
yet. Please use the current imager for a real card. Images made by this preview have only
been tried in WinUAE so far.

What we would like you to try
-----------------------------
- Go through the five pages and change things: Amiga OS, Software, Display & Pi, Disk
  layout, and Review & write.
- Load a settings file saved by the current imager (.e68). Check that your choices appear on
  the right pages. Then save it again.
- Try the Disk layout page: pick a disk, add, resize, move and delete partitions, and change
  the sizes and units.
- Resize the window and try different screen sizes and scaling.
- Tell us about anything that looks wrong or confusing, anything cut off, or anything that
  works differently from the current imager. Please give a screenshot and say which system
  you are on.

What is done
------------
- All five pages, with the same choices and rules as the current imager. The choices come
  from a built-in copy of the imager's data sheet.
- Loading and saving the current imager's settings files (.e68).
- Disk layout: MBR and GPT, the Amiga partitions inside them, and sizes in any unit. Disks
  are listed but never written to.
- Behind the scenes (tested, but not connected to the pages yet):
  - creating a disk image with its partitions and the PFS3 file system, and copying files
    onto it;
  - making config.txt and cmdline.txt. These match the current imager's files byte for byte.

What is still to do
-------------------
- Preparing the files that go on the card: screen mode and RTG settings, Wi-Fi settings,
  downloading packages and Emu68, Amiga OS files from your ADFs, icons and scripts, and
  Kickstart ROMs.
- Writing to a real SD card or USB disk (this will need administrator rights).
- The Review page: it shows sample information for now, not your settings.
- Downloading the latest data sheet. A built-in copy is used for now, and the "Input data"
  date at the bottom is not real.
- Checking for updates.
- Testing a finished image on a real Amiga and in WinUAE.

Where your files go
-------------------
On first start it makes the same folders as the current imager, next to the program:
UserFiles (Kickstarts, InstallMedia, ExistingApplications for Roadshow and Miami,
ImportFiles, SavedOutputImages, FileSystems), Settings, Temp and Logs. If it can't write
there, they are made in "Emu68 Imager" inside your Documents folder.

Notes
-----
- Windows: unzip it and run Emu68Imager.exe. The build is not signed, so Windows may show a
  SmartScreen warning: click "More info" and then "Run anyway".
- macOS (Apple silicon) and Linux: unpack the .tar.gz and run Emu68Imager. macOS may block
  it the first time because it isn't signed. If it does, allow it under System Settings >
  Privacy & Security.
