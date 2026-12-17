// Copies the Kickstart ROMs found by KickstartFinder, as the current imager's Write-KickstartRoms
// does: the one to start from onto the boot partition, and those WHDLoad wants into Devs/Kickstarts
// on the Workbench drive. One difference: the current imager's upstream Development code skips all
// of this when Workbench isn't installed, which leaves the boot partition without its ROM (issue
// 28); this always copies that one. The custom Kickstart (Capitoline) isn't made yet.
namespace Emu68Imager.Core.Install;

public static class KickstartInstaller
{
    public const string BootDrive = "Emu68Boot";

    /// <param name="installOsFiles">Whether Workbench is being installed, so there is a Devs/Kickstarts to fill.</param>
    public static void Write(IEnumerable<KickstartRom> roms, bool installOsFiles, InterimDrives drives)
    {
        foreach (var rom in roms.Where(r => r.Path.Length > 0 && r.ExcludeMessage.Length == 0))
        {
            // Written from the bytes, so a read-only ROM doesn't leave a read-only copy behind.
            var bytes = File.ReadAllBytes(rom.Path);
            if (rom.KickstartVersion.Length > 0)
                drives.Write(drives.PathOf(BootDrive, rom.Fat32Name), bytes);
            if (installOsFiles && rom.WhdLoadName.Length > 0)
                drives.Write(drives.PathOf(ScreenModeInstaller.WorkbenchDrive, @"Devs\Kickstarts\" + rom.WhdLoadName), bytes);
        }
    }
}
