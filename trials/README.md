# UI trials

Small sample apps to help decide how to take the imager forward. They are **not** part of the
imager and nothing here changes how the current version works.

Each version does exactly the same four things, so the only differences are the language,
the tools and how easy the code is to work with:

1. **Partition bar.** A 32 GB disk with a FAT32 boot partition, an Amiga (ID 76) partition and
   free space. Drag the right-hand edge of a partition to resize it. The bar stretches with
   the window.
2. **Software releases table.** Downloads `SoftwareReleases.csv` from the SupportingFiles repo,
   the same file the imager uses, and shows it.
3. **List disks.** Runs HST Imager's `list` command and shows the output. Read only: nothing
   is written to any disk. Without admin rights HST Imager says it can't see physical drives,
   which is expected.
4. **Builds for Windows, macOS and Linux** made automatically by GitHub Actions
   (`.github/workflows/ui-trials.yml`).

| Folder | Version | Status |
|---|---|---|
| `avalonia/` | C# + Avalonia | Done |
| `python/` | Python + PySide6 (Qt) | Done |
| `gliderui/` | PowerShell 7 + GliderUI | To do |
| `podeweb/` | PowerShell + Pode.Web | To do |

## Where the code is

| | C# + Avalonia | Python + PySide6 |
|---|---|---|
| Window layout | `MainWindow.axaml` (XAML, like the current WPF files) | `main_window.ui` (edit visually with `pyside6-designer`) |
| What the buttons do | `MainWindow.axaml.cs` | `main.py` |
| Partition bar | `PartitionBar.cs` | `partition_bar.py` |
| Releases download | `ReleaseList.cs` | `releases.py` |
| HST Imager | `HstImager.cs` | `hst_imager.py` |

## Trying the builds

Open the latest **UI trials** run under the Actions tab on GitHub and download the build for
your system from *Artifacts*. Unzip the download; inside is a `.zip` (Windows) or `.tar.gz`
(macOS/Linux). Extract that and run `Emu68Trial` (on macOS, `Emu68Trial.app` for the Python
version).

The builds aren't signed, so:
- **Windows** may show a SmartScreen warning: *More info* > *Run anyway*.
- **macOS** will block it the first time: right-click > *Open*, or run
  `xattr -dr com.apple.quarantine <folder>` in Terminal.

## Running from source

HST Imager isn't stored in git. Copy the imager's `Programs/HSTImager` folder to
`trials/tools/hst-imager`, or download the *console* version for your system from
https://github.com/henrikstengaard/hst-imager/releases and unzip it there.

**C# + Avalonia:** install the .NET 10 SDK, then:

    cd trials/avalonia
    dotnet run

**Python + PySide6:** install Python 3.12 or later, then:

    cd trials/python
    python -m venv .venv
    .venv/Scripts/pip install -r requirements.txt     (macOS/Linux: .venv/bin/pip)
    .venv/Scripts/python main.py                      (macOS/Linux: .venv/bin/python)

## Things to compare

- **Can you change it yourself?** Try the same small change in each, for example:
  - add a fourth column to the table showing the download URL, or
  - add a third partition, or change the partition colours, or
  - change the button text and colour.
- How easy is it to read? How much code did each need?
- How does it look on each OS? How quickly does it start?
- How big is the download? On Windows, not counting HST Imager: C# is about 32 MB
  (17 MB zipped) and Python about 67 MB (27 MB zipped). Both include everything needed,
  so nothing else has to be installed.
