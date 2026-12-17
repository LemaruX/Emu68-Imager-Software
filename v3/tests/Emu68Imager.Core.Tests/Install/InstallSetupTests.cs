using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Settings;
using Xunit;

namespace Emu68Imager.Core.Tests.Install;

public sealed class InstallSetupTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("emu68-setup").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static SettingsFile Fixture() =>
        SettingsFileFormat.Load(Path.Combine(AppContext.BaseDirectory, "Settings", "Fixtures", "full-setup.e68"));

    private InstallRequest Setup(SettingsFile file) => InstallSetup.FromSettings(file, InputDataSheet.LoadSnapshot(),
        new AppFolders(_root), [], "ft", "3.0", new DateTime(2026, 12, 17, 10, 0, 0));

    [Fact]
    public void The_pages_choices_become_the_install()
    {
        var r = Setup(Fixture());

        Assert.Equal("3.2.3", r.Context.KickstartVersion);
        Assert.Equal("Roadshow - Demo", r.Context.NetworkStack);
        Assert.Equal(("5.0", "6.0", "MBR"), (r.Context.MuiVersion, r.Context.AhiVersion, r.Context.DiskType));
        Assert.False(r.Context.RoadshowFiles);
        Assert.Equal("GlowIcons", r.IconSet);
        Assert.Equal(("Home Network", "p@ss word!"), (r.Ssid, r.WifiPassword));
        Assert.Equal(24, r.ColourDepth);
        Assert.True(r.ScreenMode is { IsRtg: true });
        Assert.True(r.WorkbenchBackdrop);
        Assert.Equal(("1920*1080-50", "PAL", "100", "ft"), (r.Boot.ScreenMode, r.Boot.AgnusType, r.Boot.SdOverclockSpeed, r.Boot.UnicamDeviceType));
        Assert.Equal(Path.Combine(_root, "Temp", "InterimAmigaDrives"), r.WorkFolder);
        Assert.Equal(Path.Combine(_root, "Temp", "WebPackagesDownload"), r.DownloadsFolder);
        Assert.Contains(r.Packages, p => p.Name == "OS Install" && p.Selected);
    }

    [Fact]
    public void An_unticked_overclock_writes_no_speed_and_blank_folders_mean_the_imagers_own()
    {
        var file = Fixture();
        file.SetBool("SDOverClock", false);
        file.Set("ROMLocation", "");
        Directory.CreateDirectory(Path.Combine(_root, "UserFiles", "Kickstarts"));

        var r = Setup(file);

        Assert.Equal("", r.Boot.SdOverclockSpeed);
        Assert.Equal(KickstartSearchLimit.None, r.Kickstarts.Limit);
        Assert.Null(r.Kickstarts.Main);
        Assert.Contains("No Kickstart ROM for Workbench 3.2.3 was found.", InstallBuilder.Problems(r));
    }

    [Fact]
    public void Roadshow_files_are_used_only_for_the_roadshow_choice()
    {
        var file = Fixture();
        file.Set("NetworkStack", "AmiTCPNG");

        var r = Setup(file);

        Assert.False(r.UserFiles.ContainsKey("Roadshow - Full"));
        Assert.Equal("AmiTCPNG", r.Context.NetworkStack);
    }
}
