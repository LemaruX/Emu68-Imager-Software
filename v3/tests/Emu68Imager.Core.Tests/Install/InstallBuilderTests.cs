// What stops an install before anything is written. Running the steps needs real install media and
// downloads, so the whole of Build isn't run here.
using Emu68Imager.Core.Boot;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;

namespace Emu68Imager.Core.Tests.Install;

public class InstallBuilderTests
{
    private static InstallRequest Request(bool installOs)
    {
        var sheet = InputDataSheet.LoadSnapshot();
        return new InstallRequest
        {
            Sheet = sheet,
            Context = new PackageContext("3.1", "Release", "", false, "") { InstallOsFiles = installOs },
            Packages = [],
            Layout = DiskLayout.CreateDefault(DiskSetup.For(DiskType.Mbr, sheet), 32_000_000_000),
            Boot = new BootSettings(),
            Kickstarts = new KickstartSearch([], [], KickstartSearchLimit.None),
            DownloadsFolder = "unused",
            WorkFolder = "unused",
            MediaNeeded = [new InstallMediaNeeded("Workbench3_1", "ADF", "Workbench 3.1", "", "")],
        };
    }

    [Fact]
    public void A_missing_kickstart_screen_mode_and_disk_are_each_reported()
    {
        Assert.Equal(
            ["No Kickstart ROM for Workbench 3.1 was found.", "No Workbench screen mode is chosen.", "The install media Workbench 3.1 wasn't found."],
            InstallBuilder.Problems(Request(installOs: true)));
        Assert.Throws<InvalidOperationException>(() => InstallBuilder.Build(Request(installOs: true)));
    }

    [Fact]
    public void Without_workbench_only_the_kickstart_is_needed() =>
        Assert.Equal(["No Kickstart ROM for Workbench 3.1 was found."], InstallBuilder.Problems(Request(installOs: false)));
}
