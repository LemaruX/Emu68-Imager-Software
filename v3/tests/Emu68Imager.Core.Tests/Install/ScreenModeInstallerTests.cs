// Putting the screen mode files on the Workbench drive. The files' bytes are checked against the
// current imager in Display/ScreenModeFilesTests; this checks where they go.
using Emu68Imager.Core.Display;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;

namespace Emu68Imager.Core.Tests.Install;

public sealed class ScreenModeInstallerTests : IDisposable
{
    private static readonly InputDataSheet Sheet = InputDataSheet.LoadSnapshot();
    private static readonly ScreenModes Modes = ScreenModes.FromSheet(Sheet);

    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    [Fact]
    public void Rtg_files_go_where_write_screenmodes_puts_them()
    {
        var drives = new InterimDrives(_dir.FullName);
        var mode = Modes.WorkbenchModes.Single(m => m.FriendlyName == "VideoCore:1280x720 32bit BGRA (1280*720)");
        var files = ScreenModeFiles.Build(mode, 24, Modes.WorkbenchModes, P96ResolutionSet.FromSheet(Sheet).Included, false);

        ScreenModeInstaller.Write(files, drives);

        string[] expected =
        [
            @"System\Devs\Picasso96Settings",
            @"System\Devs\Picasso96Settings_P96v3",
            @"System\Prefs\Env-Archive\Sys\ScreenMode.prefs",
            @"System\Prefs\Env-Archive\Sys\ScreenMode.prefs.User",
            @"System\Prefs\Env-Archive\Sys\ScreenMode.prefs.UAE",
            @"System\Prefs\Env-Archive\ScreenModeChipset",
        ];
        foreach (var path in expected)
        {
            var full = Path.Combine(_dir.FullName, path.Replace('\\', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(full), path);
        }
        Assert.Equal(expected.Length, Directory.GetFiles(_dir.FullName, "*", SearchOption.AllDirectories).Length);
        Assert.Equal(files["Prefs/Env-Archive/ScreenModeChipset"],
            File.ReadAllBytes(Path.Combine(_dir.FullName, "System", "Prefs", "Env-Archive", "ScreenModeChipset")));
    }

    [Fact]
    public void They_replace_copies_written_earlier()
    {
        var drives = new InterimDrives(_dir.FullName);
        var earlier = drives.PathOf("System", @"devs\picasso96settings");
        drives.Write(earlier, [1, 2, 3]);
        var mode = Modes.WorkbenchModes.Single(m => m.FriendlyName == "PAL:High Res. (640*256)");
        var files = ScreenModeFiles.Build(mode, 4, Modes.WorkbenchModes, P96ResolutionSet.FromSheet(Sheet).Included, false);

        ScreenModeInstaller.Write(files, drives);

        Assert.Equal(files["Devs/Picasso96Settings"], File.ReadAllBytes(earlier));
        Assert.Single(drives.Overwritten);
    }
}
