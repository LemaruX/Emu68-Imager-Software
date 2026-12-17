// Puts the Wi-Fi settings file (Network/WirelessPrefs) on the Workbench drive, as the current
// imager's Write-WirelessPrefs does: only when both the network name and the password are filled in.
using Emu68Imager.Core.Network;

namespace Emu68Imager.Core.Install;

public static class WirelessInstaller
{
    /// <returns>Whether a file was written.</returns>
    public static bool Write(string? ssid, string? password, InterimDrives drives)
    {
        var bytes = WirelessPrefs.Build(ssid, password);
        if (bytes is null)
            return false;
        drives.Write(drives.PathOf(ScreenModeInstaller.WorkbenchDrive, WirelessPrefs.Path.Replace('/', '\\')), bytes);
        return true;
    }
}
