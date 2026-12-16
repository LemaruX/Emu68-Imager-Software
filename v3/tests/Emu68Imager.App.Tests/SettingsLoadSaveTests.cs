// Loading a settings file into the pages and saving it again. The fixtures were saved by the
// current imager (see Emu68Imager.Core.Tests/Settings/Fixtures).
using System.Text;
using Emu68Imager.App.ViewModels;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.Tests;

public sealed class SettingsLoadSaveTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private string TempFile(string name = "saved.e68") => Path.Combine(_dir.FullName, name);

    private static T Step<T>(MainViewModel vm) => vm.Steps.OfType<T>().Single();

    // A copy of the full set-up fixture with some settings changed.
    private string FixtureWith(params (string Name, string Value)[] changes)
    {
        var file = SettingsFileFormat.Load(Fixture("full-setup.e68"));
        foreach (var (name, value) in changes)
            file.Set(name, value);
        var path = TempFile("changed.e68");
        SettingsFileFormat.Save(file, path);
        return path;
    }

    [Fact]
    public void A_file_loaded_and_saved_without_changes_comes_out_byte_for_byte()
    {
        var vm = new MainViewModel();

        Assert.True(vm.LoadSettings(Fixture("full-setup.e68")));
        Assert.True(vm.SaveSettings(TempFile()));

        Assert.Equal(File.ReadAllBytes(Fixture("full-setup.e68")), File.ReadAllBytes(TempFile()));
    }

    [Fact]
    public void Loading_shows_the_settings_on_every_page()
    {
        var vm = new MainViewModel();
        vm.LoadSettings(Fixture("full-setup.e68"));

        var os = Step<AmigaOsViewModel>(vm);
        Assert.Equal("3.2.3", os.SelectedOs?.Version);
        Assert.Equal(@"C:\Amiga\Kickstarts", os.KickstartFolder);

        var software = Step<SoftwareViewModel>(vm);
        Assert.Equal("6.0", software.SelectedAhi.Value);
        Assert.Equal("Roadshow - Demo", software.SelectedNetworkStack.Value);
        Assert.Equal("Home Network", software.Ssid);
        Assert.Equal("english, deutsch, français", software.LanguagesText);
        // Only the packages that apply are shown; "Hidden" isn't.
        Assert.Equal(["WHDLoad", "Directory Opus 4"], software.Packages.Select(p => p.Name));
        Assert.Equal("Tools/DOpus4", software.Packages[1].InstallPath);
        Assert.Contains("Workbench", software.Drives);

        var display = Step<DisplayViewModel>(vm);
        Assert.Equal("1080p 50hz", display.SelectedPiScreenMode.Label);
        Assert.Equal("RTG", display.SelectedOutputType.Value);
        Assert.Equal("VideoCore:1920x1080 32bit BGRA (1920*1080)", display.SelectedWorkbenchScreenMode?.Mode.FriendlyName);
        Assert.Equal(24, display.SelectedDepth?.Bits);
        Assert.True(display.UnicamEnabled);
        Assert.Equal("1000", display.UnicamAspectRatio);
        Assert.Equal("100", display.SelectedSdSpeed.Value);
        Assert.Equal("PAL", display.SelectedAgnus.Value);

        var disk = Step<DiskLayoutViewModel>(vm);
        Assert.True(disk.WriteToDisk);
        Assert.Equal(@"\\.\PhysicalDrive2", disk.SelectedDisk.Path);
        Assert.Equal(DiskType.Mbr, disk.DiskType);

        Assert.False(vm.NoticeIsError);
        Assert.Equal("Loaded the settings from full-setup.e68.", vm.Notice);
    }

    [Fact]
    public void Changes_on_the_pages_are_saved()
    {
        var vm = new MainViewModel();
        vm.LoadSettings(Fixture("full-setup.e68"));

        var software = Step<SoftwareViewModel>(vm);
        software.SelectedAhi = software.AhiVersions.Single(a => a.Label == "None");
        software.Packages[1].Selected = true;
        software.Packages[1].InstallPath = "Utilities/DOpus";
        var display = Step<DisplayViewModel>(vm);
        display.SelectedAgnus = display.AgnusTypes.Single(a => a.Label == "Automatic");
        display.SelectedPiScreenMode = display.PiScreenModes.Single(m => m.Value == "Custom");
        display.CustomWidth = "1280";
        var disk = Step<DiskLayoutViewModel>(vm);
        disk.DiskTypeIndex = 1;
        disk.WriteToDisk = false;
        disk.ImagePath = "/home/amiga/pistorm.img";
        vm.SaveSettings(TempFile());

        var saved = SettingsFileFormat.Load(TempFile());
        Assert.Equal("", saved.Get("AHIVersion"));
        Assert.Equal("", saved.Get("AgnusType"));
        Assert.Equal("Custom", saved.Get("ScreenModetoUse"));
        Assert.Equal("Custom ScreenMode", saved.Get("ScreenModetoUseFriendlyName"));
        Assert.Equal("1280", saved.Get("CustomScreenMode_Width"));
        Assert.Equal("GPT", saved.Get("DiskType"));
        Assert.Equal("Image", saved.Get("OutputType"));
        Assert.Equal("/home/amiga/pistorm.img", saved.Get("OutputPath"));
        var dopus = saved.Packages.Rows.Single(r => r["PackageName"] == "DOpus");
        Assert.Equal("True", dopus["PackageNameUserSelected"]);
        Assert.Equal("Utilities/DOpus", dopus["PackageUserPath"]);
        // Untouched settings stay as they were.
        Assert.Equal("Home Network", saved.Get("SSID"));
        Assert.Equal(@"C:\Amiga\Kickstarts\A1200.47.115.rom", saved.Kickstarts.Rows.Single()["KickstartPath"]);
    }

    [Fact]
    public void Switched_off_options_keep_their_numbers_in_the_file()
    {
        var vm = new MainViewModel();
        vm.LoadSettings(Fixture("full-setup.e68"));

        var display = Step<DisplayViewModel>(vm);
        display.UnicamEnabled = false;
        display.UnicamSizeX = "999"; // not saved while Unicam is off
        display.SdOverclock = false;
        vm.SaveSettings(TempFile());

        var saved = SettingsFileFormat.Load(TempFile());
        Assert.Equal("False", saved.Get("UnicamEnabled"));
        Assert.Equal("720", saved.Get("UnicamSizeX"));
        Assert.Equal("False", saved.Get("SDOverClock"));
        Assert.Equal("100", saved.Get("SDOverClockSpeed"));
    }

    [Fact]
    public void Values_v3_doesnt_list_yet_are_shown_and_kept()
    {
        var path = FixtureWith(("NetworkStack", "AmiTCP"), ("KickstartVersiontoUse", "3.1.4"),
            ("KickstartVersiontoUseFriendlyName", "Workbench 3.1.4"), ("SelectedIconSet", "Coloricons"));

        var vm = new MainViewModel();
        vm.LoadSettings(path);
        vm.SaveSettings(TempFile());

        Assert.Equal("AmiTCP", Step<SoftwareViewModel>(vm).SelectedNetworkStack.Label);
        Assert.Equal("Workbench 3.1.4", Step<AmigaOsViewModel>(vm).SelectedOs?.Name);
        var saved = SettingsFileFormat.Load(TempFile());
        Assert.Equal("AmiTCP", saved.Get("NetworkStack"));
        Assert.Equal("3.1.4", saved.Get("KickstartVersiontoUse"));
        Assert.Equal("Workbench 3.1.4", saved.Get("KickstartVersiontoUseFriendlyName"));
        Assert.Equal("Coloricons", saved.Get("SelectedIconSet"));
    }

    [Fact]
    public void A_disk_that_isnt_connected_is_reported()
    {
        var vm = new MainViewModel();

        vm.LoadSettings(FixtureWith(("OutputPath", @"\\.\PhysicalDrive9")));

        Assert.False(vm.NoticeIsError);
        Assert.Contains(@"\\.\PhysicalDrive9, which isn't connected", vm.Notice);
    }

    [Fact]
    public void A_file_that_isnt_a_settings_file_is_refused_and_nothing_changes()
    {
        var path = TempFile("notes.e68");
        File.WriteAllText(path, "Just some notes", Encoding.UTF8);
        var vm = new MainViewModel();
        var ssidBefore = Step<SoftwareViewModel>(vm).Ssid;

        Assert.False(vm.LoadSettings(path));

        Assert.True(vm.NoticeIsError);
        Assert.Equal("Couldn't load notes.e68: This is not an Emu68 Imager settings file.", vm.Notice);
        Assert.Equal(ssidBefore, Step<SoftwareViewModel>(vm).Ssid);
    }

    [Fact]
    public void A_file_saved_without_loading_one_is_a_valid_settings_file()
    {
        var vm = new MainViewModel();
        Step<SoftwareViewModel>(vm).WifiPassword = "semi;colon";

        Assert.True(vm.SaveSettings(TempFile()));

        var saved = SettingsFileFormat.Load(TempFile());
        Assert.Equal(SettingsFile.FormatVersion, saved.Version);
        Assert.Equal("semi;colon", saved.Get("WifiPassword"));
        Assert.Equal("", saved.Get("AHIVersion"));
        Assert.Equal("MBR", saved.Get("DiskType"));
        Assert.Equal("Saved the settings to saved.e68.", vm.Notice);
    }
}
