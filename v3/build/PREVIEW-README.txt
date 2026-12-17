Emu68 Imager v3 - test preview
==============================

This is an early test build of the new Emu68 Imager. It is a rewrite of the current imager
that runs on Windows, macOS and Linux.

It can make an image file (.img or .vhd) or write straight to an SD card or USB disk.
Writing to a disk erases everything on it. The imager asks you to agree first, then asks for
administrator rights (on Windows the usual "allow this app to make changes" prompt; on Linux
and macOS your password). Writing to a real card is new and untested: please try it only with
a card that holds nothing you need. Images made by this preview have been tried in WinUAE.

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
- Disk layout: MBR and GPT, the Amiga partitions inside them, and sizes in any unit.
- Review & write: the choices, notes to read before you start, and Write, which downloads
  what is needed and makes the image file or writes the disk, with a progress bar and a log.
- Your own Roadshow, Miami and Picasso96 files are used when found (not yet tried with real
  purchased files).
- Checking for a newer release at start-up, and the date of the input data at the bottom.

What is still to do
-------------------
- Adding USB to the Kickstart (custom Kickstart). Untick it on the Software page for now.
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
