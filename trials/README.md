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
| `gliderui/` | PowerShell 7 + GliderUI | Done |
| `podeweb/` | PowerShell + Pode.Web | Done |

## Where the code is

| | C# + Avalonia | Python + PySide6 |
|---|---|---|
| Window layout | `MainWindow.axaml` (XAML, like the current WPF files) | `main_window.ui` (edit visually with `pyside6-designer`) |
| What the buttons do | `MainWindow.axaml.cs` | `main.py` |
| Partition bar | `PartitionBar.cs` | `partition_bar.py` |
| Releases download | `ReleaseList.cs` | `releases.py` |
| HST Imager | `HstImager.cs` | `hst_imager.py` |

For the two PowerShell versions:

| | PowerShell 7 + GliderUI | PowerShell + Pode.Web |
|---|---|---|
| Window layout | `MainWindow.axaml` (Avalonia XAML) | built with PowerShell commands in `Start.ps1` |
| What the buttons do, startup | `Start.ps1` | `Start.ps1` |
| Partition bar | `Functions/PartitionBar.ps1` | `public/partition-bar.js` (JavaScript, runs in the browser) and `public/partition-bar.css` |
| Releases download | `Functions/Releases.ps1` | `Functions/Releases.ps1` |
| HST Imager | `Functions/HstImager.ps1` | `Functions/HstImager.ps1` |

## Trying the builds

Open the latest **UI trials** run under the Actions tab on GitHub and download the build for
your system from *Artifacts*. Unzip the download; inside is a `.zip` (Windows) or `.tar.gz`
(macOS/Linux). Extract that, then:

- **C# + Avalonia:** run `Emu68Trial`.
- **Python + PySide6:** run `Emu68Trial` (on macOS, `Emu68Trial.app`).
- **PowerShell 7 + GliderUI:** needs PowerShell 7.4 or later. Run `pwsh ./Start.ps1`.
  GliderUI is included, so nothing else to install.
- **PowerShell + Pode.Web:** run `pwsh ./Start.ps1`, or on Windows also
  `powershell -ExecutionPolicy Bypass -File .\Start.ps1` (Windows PowerShell 5.1).
  Pode and Pode.Web are included.

HST Imager is included in every build.

The builds aren't signed, so:
- **Windows** may show a SmartScreen warning: *More info* > *Run anyway*. For the PowerShell
  versions you may need to unblock the downloaded zip first (right-click > Properties >
  *Unblock*), or run with `-ExecutionPolicy Bypass`.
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

**PowerShell 7 + GliderUI:** install PowerShell 7.4 or later, then in `pwsh`:

    Install-Module GliderUI -Scope CurrentUser
    Install-GLIServer -Repository PSGallery
    cd trials/gliderui
    ./Start.ps1

(`-Repository PSGallery` is needed on PowerShell 7.7, otherwise `Install-GLIServer` fails.)

**PowerShell + Pode.Web:** nothing to install first: it downloads Pode and Pode.Web into
`trials/podeweb/Modules` the first time. Works with PowerShell 7 *and* Windows PowerShell 5.1:

    cd trials/podeweb
    pwsh ./Start.ps1            (or on Windows:  powershell -ExecutionPolicy Bypass -File .\Start.ps1)

It opens in an Edge app window on Windows, or the normal browser elsewhere. Use the
*Close the trial* button to stop it: closing the window alone leaves the server running
(stop it with Ctrl+C in the console).

## What we found building them

- **C# + Avalonia:** smallest download, catches mistakes when it's built, smooth dragging.
  The partition bar is drawn directly, so it's the most flexible.
- **Python + PySide6:** about the same amount of code as C#. Needed some trimming to get the
  download size down (Qt brings a lot with it). The window layout can be edited visually in
  Qt Designer.
- **PowerShell 7 + GliderUI:** closest to today's code: XAML + `FindControl` + scriptblocks.
  Each mouse move goes from the window to PowerShell and back, so during a fast drag the bar
  trails slightly behind the mouse. Every user needs PowerShell 7.4+ (could be shipped with
  the app). Young library (0.7.x) with one developer, and no Intel Mac support.
- **PowerShell + Pode.Web:** the same code ran on PowerShell 5.1 and 7, so one codebase could
  cover Windows (5.1) and Mac/Linux (7). The partition bar had to be written in JavaScript,
  and it looks and behaves like a web page (page scrolls, browser-style controls). It runs a
  small web server limited to this computer. Pode.Web 1.0 is a release candidate.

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
