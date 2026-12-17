// Puts the screen mode files (Display/ScreenModeFiles) on the Workbench drive, as the current
// imager's Write-ScreenModes does: the Picasso96 settings in Devs, ScreenMode.prefs (and its .User
// and .UAE copies) in Prefs/Env-Archive/Sys, and ScreenModeChipset in Prefs/Env-Archive. They are
// written after the Workbench and package files, so they replace any copies those brought.
using Emu68Imager.Core.Display;

namespace Emu68Imager.Core.Install;

public static class ScreenModeInstaller
{
    /// <summary>The drive the current imager writes them to (InterimAmigaDrives\System).</summary>
    public const string WorkbenchDrive = "System";

    /// <param name="files">From <see cref="ScreenModeFiles.Build"/>: paths on the Workbench drive, "/" between folders.</param>
    public static void Write(IReadOnlyDictionary<string, byte[]> files, InterimDrives drives)
    {
        foreach (var (path, bytes) in files)
            drives.Write(drives.PathOf(WorkbenchDrive, path.Replace('/', '\\')), bytes);
    }
}
