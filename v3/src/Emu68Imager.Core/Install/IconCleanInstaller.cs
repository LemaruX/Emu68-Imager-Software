// The script that tidies the drives' icons on the Amiga's first start, S/OneTimeRunWB/IconClean, as
// the current imager's Write-IconCleanScript makes it: a line for every Amiga drive, then the
// WBStartup windows. One difference: the current imager spells the folder "WBSstartup" in one line,
// which then does nothing (issue 26); this spells it right.
using System.Text;

namespace Emu68Imager.Core.Install;

public static class IconCleanInstaller
{
    /// <param name="volumeNames">The volume names of the Amiga partitions, in disk order.</param>
    public static void Write(IEnumerable<string> volumeNames, InterimDrives drives)
    {
        // The system drive is named by its assign, as long as it still has its usual name.
        var lines = volumeNames
            .Select(name => name.Equals("Workbench", StringComparison.OrdinalIgnoreCase) ? "Sys" : name)
            .Select(name => $"C:iconclean {name}: -r sort name RESIZE CENTRE QUIET")
            .Append("c:iconpos >NIL: Sys:WBStartup/Disabled.info XPOS=13 YPOS=222 DWIDTH=244 DHEIGHT=235")
            .Append("C:iconclean SYS:WBStartup/Disabled -r sort name CENTRE QUIET")
            .Append("c:iconpos >NIL: Sys:WBStartup.info XPOS=13 YPOS=222 DWIDTH=244 DHEIGHT=235");

        drives.Write(drives.PathOf(ScreenModeInstaller.WorkbenchDrive, @"S\OneTimeRunWB\IconClean"),
            Encoding.Latin1.GetBytes(string.Join('\n', lines)));
    }
}
