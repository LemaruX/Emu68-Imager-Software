// The first-start icon tidying script. The expected lines are the current imager's
// Write-IconCleanScript's, with its "WBSstartup" spelt right (issue 26).
using System.Text;
using Emu68Imager.Core.Install;

namespace Emu68Imager.Core.Tests.Install;

public sealed class IconCleanInstallerTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    [Fact]
    public void Every_amiga_drive_is_tidied_and_then_the_wbstartup_windows()
    {
        IconCleanInstaller.Write(["Workbench", "Work", "Games"], new InterimDrives(_dir.FullName));

        var expected = string.Join('\n',
            "C:iconclean Sys: -r sort name RESIZE CENTRE QUIET",
            "C:iconclean Work: -r sort name RESIZE CENTRE QUIET",
            "C:iconclean Games: -r sort name RESIZE CENTRE QUIET",
            "c:iconpos >NIL: Sys:WBStartup/Disabled.info XPOS=13 YPOS=222 DWIDTH=244 DHEIGHT=235",
            "C:iconclean SYS:WBStartup/Disabled -r sort name CENTRE QUIET",
            "c:iconpos >NIL: Sys:WBStartup.info XPOS=13 YPOS=222 DWIDTH=244 DHEIGHT=235");
        Assert.Equal(Encoding.Latin1.GetBytes(expected),
            File.ReadAllBytes(Path.Combine(_dir.FullName, "System", "S", "OneTimeRunWB", "IconClean")));
    }
}
