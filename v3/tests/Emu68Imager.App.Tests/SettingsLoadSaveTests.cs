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
    public void The_usual_folders_are_not_written_into_a_settings_file()
    {
        var vm = new MainViewModel(TestDisks.List);
        var os = Step<AmigaOsViewModel>(vm);
        var file = SettingsFile.CreateNew();

        os.SaveSettings(file);
        Assert.Equal("", file.Get("ROMLocation"));
        Assert.Equal("", file.Get("InstallMediaLocation"));

        // Loading it brings back this copy's own folders, whatever was showing before.
        os.KickstartFolder = "elsewhere";
        os.LoadSettings(file, []);
        Assert.Equal(vm.Folders.Kickstarts, os.KickstartFolder);
        Assert.Equal(vm.Folders.InstallMedia, os.InstallMediaFolder);
    }

    [Fact]
    public void Deleting_downloaded_files_is_off_to_start_with_and_is_saved_and_loaded()
    {
        var review = Step<ReviewViewModel>(new MainViewModel(TestDisks.List));
        var file = SettingsFile.CreateNew();
        Assert.False(review.DeleteDownloads);

        review.SaveSettings(file);
        Assert.Equal(false, file.GetBool("DeleteAllDownloadedFiles"));

        file.SetBool("DeleteAllDownloadedFiles", true);
        review.LoadSettings(file, []);
        Assert.True(review.DeleteDownloads);
    }

    [Fact]
    public void A_file_loaded_and_saved_without_changes_comes_out_byte_for_byte()
    {
        var vm = new MainViewModel(TestDisks.List);

        Assert.True(vm.LoadSettings(Fixture("full-setup.e68")));
        Assert.True(vm.SaveSettings(TempFile()));

        Assert.Equal(File.ReadAllBytes(Fixture("full-setup.e68")), File.ReadAllBytes(TempFile()));
    }

    [Fact]
    public void Loading_shows_the_settings_on_every_page()
    {
        var vm = new MainViewModel(TestDisks.List);
        vm.LoadSettings(Fixture("full-setup.e68"));

        var os = Step<AmigaOsViewModel>(vm);
        Assert.Equal("3.2.3", os.SelectedOs?.Version);
        Assert.Equal(@"C:\Amiga\Kickstarts", os.KickstartFolder);

        var software = Step<SoftwareViewModel>(vm);
        Assert.Equal("6.0", software.SelectedAhi.Value);
        Assert.Equal("Roadshow - Demo", software.SelectedNetworkStack.Value);
        Assert.Equal("Home Network", software.Ssid);
        Assert.Equal(["English", "French", "German"], software.Languages.Where(l => l.IsSelected).Select(l => l.Name));
        // The file's choices show on the packages the input data offers; "Hidden" isn't one of them.
        Assert.DoesNotContain(software.Packages, p => p.Key == "Hidden");
        Assert.True(software.Packages.Single(p => p.Key == "HippoPlayer").Selected);
        var amp = software.Packages.Single(p => p.Key == "AmigaAmp");
        Assert.True(amp.Selected);
        Assert.Equal("Work", amp.InstallDrive);
        Assert.Equal(@"Music\AmigaAmp", amp.InstallPath);
        // Not in the file, so it starts as the input data says: Directory Opus installs by default.
        Assert.True(software.Packages.Single(p => p.Key == "DirectoryOpus").Selected);

        var display = Step<DisplayViewModel>(vm);
        Assert.Equal("1080p 50hz", display.SelectedPiScreenMode.Label);
        Assert.Equal("RTG", display.SelectedOutputType.Value);
        Assert.Equal("VideoCore:1920x1080 32bit BGRA (1920*1080)", display.SelectedWorkbenchScreenMode?.Mode.FriendlyName);
        Assert.Equal(24, display.SelectedDepth?.Bits);
        Assert.True(display.UnicamEnabled);
        Assert.Equal("1000", display.UnicamAspectRatio);
        Assert.True(display.UnicamScanLinesEnabled);   // the file has scan lines 0 and 0
        Assert.Equal("100", display.SelectedSdSpeed.Value);
        Assert.Equal("PAL", display.SelectedAgnus.Value);

        var disk = Step<DiskLayoutViewModel>(vm);
        Assert.True(disk.WriteToDisk);
        Assert.Equal(TestDisks.SdCard, disk.SelectedDisk);
        Assert.Equal(DiskType.Mbr, disk.DiskType);
        Assert.Equal(["EMU68BOOT", "ID 76", "SHARED"], disk.Disk!.Rows.Select(r => r.Name));
        Assert.Equal(["Workbench", "Work"], disk.Amiga!.Rows.Select(r => r.Name));
        Assert.Equal(@"C:\Amiga\My Files", disk.Amiga.Rows[1].Partition.ImportedFilesPath);

        Assert.False(vm.NoticeIsError);
        Assert.Equal("Loaded the settings from full-setup.e68.", vm.Notice);
    }

    [Fact]
    public void Changes_on_the_pages_are_saved()
    {
        var vm = new MainViewModel(TestDisks.List);
        vm.LoadSettings(Fixture("full-setup.e68"));

        var software = Step<SoftwareViewModel>(vm);
        software.SelectedAhi = software.AhiVersions.Single(a => a.Label == "None");
        var amp = software.Packages.Single(p => p.Key == "AmigaAmp");
        amp.Selected = false;
        amp.InstallPath = "Music/Amp";
        var display = Step<DisplayViewModel>(vm);
        display.SelectedAgnus = display.AgnusTypes.Single(a => a.Label == "Automatic");
        display.SelectedPiScreenMode = display.PiScreenModes.Single(m => m.Value == "Custom");
        display.CustomWidth = "1280";
        var disk = Step<DiskLayoutViewModel>(vm);
        disk.SelectedDiskType = disk.DiskTypes.Single(t => t.Type == DiskType.Gpt);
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
        var savedAmp = saved.Packages.Rows.Single(r => r["PackageName"] == "AmigaAmp");
        Assert.Equal("False", savedAmp["PackageNameUserSelected"]);
        Assert.Equal("Music/Amp", savedAmp["PackageUserPath"]);
        // Untouched settings stay as they were.
        Assert.Equal("Home Network", saved.Get("SSID"));
        Assert.Equal(@"C:\Amiga\Kickstarts\A1200.47.115.rom", saved.Kickstarts.Rows.Single()["KickstartPath"]);
    }

    [Fact]
    public void Switched_off_options_keep_their_numbers_in_the_file()
    {
        var vm = new MainViewModel(TestDisks.List);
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

        var vm = new MainViewModel(TestDisks.List);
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
        var vm = new MainViewModel(TestDisks.List);

        vm.LoadSettings(FixtureWith(("OutputPath", @"\disk9")));

        Assert.False(vm.NoticeIsError);
        Assert.Contains(@"\disk9, which isn't connected", vm.Notice);
        // As in the current imager, the partitions are still loaded.
        Assert.True(Step<DiskLayoutViewModel>(vm).HasLayout);
    }

    [Fact]
    public void A_disk_now_smaller_than_the_saved_one_is_not_imported()
    {
        var vm = new MainViewModel(TestDisks.List);

        vm.LoadSettings(FixtureWith(("OutputPath", @"\disk3")));

        Assert.Contains("The SD card you used is not available. Cannot import disk!", vm.Notice);
        Assert.False(Step<DiskLayoutViewModel>(vm).HasLayout);
    }

    [Fact]
    public void A_file_that_isnt_a_settings_file_is_refused_and_nothing_changes()
    {
        var path = TempFile("notes.e68");
        File.WriteAllText(path, "Just some notes", Encoding.UTF8);
        var vm = new MainViewModel(TestDisks.List);
        var ssidBefore = Step<SoftwareViewModel>(vm).Ssid;

        Assert.False(vm.LoadSettings(path));

        Assert.True(vm.NoticeIsError);
        Assert.Equal("Couldn't load notes.e68: This is not an Emu68 Imager settings file.", vm.Notice);
        Assert.Equal(ssidBefore, Step<SoftwareViewModel>(vm).Ssid);
    }

    [Fact]
    public void A_file_saved_without_loading_one_is_a_valid_settings_file()
    {
        var vm = new MainViewModel(TestDisks.List);
        Step<SoftwareViewModel>(vm).WifiPassword = "semi;colon";

        Assert.True(vm.SaveSettings(TempFile()));

        var saved = SettingsFileFormat.Load(TempFile());
        Assert.Equal(SettingsFile.FormatVersion, saved.Version);
        Assert.Equal("semi;colon", saved.Get("WifiPassword"));
        Assert.Equal("", saved.Get("AHIVersion"));
        Assert.Equal("MBR", saved.Get("DiskType"));
        Assert.Equal("Saved the settings to saved.e68.", vm.Notice);
    }

    [Fact]
    public void A_new_settings_file_gets_a_row_for_every_package()
    {
        var vm = new MainViewModel(TestDisks.List);
        var software = Step<SoftwareViewModel>(vm);
        software.Packages.Single(p => p.Key == "AmigaAmp").Selected = true;

        vm.SaveSettings(TempFile());

        var rows = SettingsFileFormat.Load(TempFile()).Packages.Rows;
        Assert.True(rows.Count >= software.Packages.Count);
        Assert.Equal("True", rows.Single(r => r["PackageName"] == "AmigaAmp")["PackageNameUserSelected"]);
        Assert.Equal("True", rows.Single(r => r["PackageName"] == "DirectoryOpus")["PackageNameUserSelected"]);
    }

    [Fact]
    public void The_package_list_follows_the_workbench_version_and_keeps_the_users_changes()
    {
        var vm = new MainViewModel(TestDisks.List);
        var os = Step<AmigaOsViewModel>(vm);
        var software = Step<SoftwareViewModel>(vm);
        os.SelectedOs = os.OsChoices.Single(o => o.Version == "3.2.3");
        Assert.Contains(software.Packages, p => p.Key == "Github Downloader");
        Assert.DoesNotContain(software.Packages, p => p.Key == "ClassAct");
        software.Packages.Single(p => p.Key == "AmigaAmp").Selected = true;

        os.SelectedOs = os.OsChoices.Single(o => o.Version == "3.1");

        Assert.DoesNotContain(software.Packages, p => p.Key == "Github Downloader");
        Assert.Contains(software.Packages, p => p.Key == "ClassAct");
        Assert.True(software.Packages.Single(p => p.Key == "AmigaAmp").Selected);
    }

    [Fact]
    public void A_package_that_has_to_go_in_one_place_cant_be_moved()
    {
        var software = Step<SoftwareViewModel>(new MainViewModel(TestDisks.List));

        Assert.False(software.Packages.Single(p => p.Key == "bustest").CanChangeLocation);
        Assert.True(software.Packages.Single(p => p.Key == "DirectoryOpus").CanChangeLocation);
    }

    [Fact]
    public void Usb_starts_off_and_every_poseidon_version_is_offered_for_any_emu68()
    {
        var vm = new MainViewModel(TestDisks.List);
        var software = Step<SoftwareViewModel>(vm);

        Assert.False(software.EnableUsbStack);
        Assert.Equal("", software.SelectedUsbStack.Value);
        Assert.Equal(["", "4.x", "6.x"], software.UsbStacks.Select(u => u.Value));
    }

    [Fact]
    public void Ticking_usb_picks_the_emu68_versions_usual_poseidon()
    {
        var vm = new MainViewModel(TestDisks.List);
        var os = Step<AmigaOsViewModel>(vm);
        var software = Step<SoftwareViewModel>(vm);

        // A stable release has no usual Poseidon version, so none is picked (as in the current imager).
        os.SelectedEmu68Version = os.Emu68Versions.Single(v => v.Value == "Release");
        software.EnableUsbStack = true;
        Assert.Equal("", software.SelectedUsbStack.Value);
        software.SelectedUsbStack = software.UsbStacks.Single(u => u.Value == "6.x");   // can still be chosen
        software.EnableUsbStack = false;
        Assert.Equal("", software.SelectedUsbStack.Value);

        os.SelectedEmu68Version = os.Emu68Versions.Single(v => v.Value == "WIP");
        Assert.True(software.EnableUsbStack);              // a beta switches USB on...
        Assert.Equal("4.x", software.SelectedUsbStack.Value); // ...with its usual Poseidon
        os.SelectedEmu68Version = os.Emu68Versions.Single(v => v.Value == "Release");
        Assert.False(software.EnableUsbStack);             // a stable release switches it off
    }

    [Fact]
    public void Usb_in_the_kickstart_is_only_for_workbench_3_2_3()
    {
        var vm = new MainViewModel(TestDisks.List);
        var os = Step<AmigaOsViewModel>(vm);
        var software = Step<SoftwareViewModel>(vm);
        os.SelectedOs = os.OsChoices.Single(o => o.Version == "3.2.3");
        software.EnableUsbStack = true;
        software.AddUsbToKickstart = true;
        Assert.True(software.CanAddUsbToKickstart);

        os.SelectedOs = os.OsChoices.Single(o => o.Version == "3.1");

        Assert.False(software.CanAddUsbToKickstart);
        Assert.False(software.AddUsbToKickstart);
    }

    [Fact]
    public void The_network_stack_choices_follow_the_emu68_version()
    {
        var vm = new MainViewModel(TestDisks.List);
        var os = Step<AmigaOsViewModel>(vm);
        var software = Step<SoftwareViewModel>(vm);

        os.SelectedEmu68Version = os.Emu68Versions.Single(v => v.Value == "WIP");

        Assert.Contains(software.NetworkStacks, n => n.Value == "lwip-amiga");
        os.SelectedEmu68Version = os.Emu68Versions.Single(v => v.Value == "Release");
        Assert.DoesNotContain(software.NetworkStacks, n => n.Value == "lwip-amiga");
        Assert.Contains(software.NetworkStacks, n => n.Value == "Roadshow - Demo");
    }

    [Fact]
    public void Icon_sets_and_languages_follow_the_workbench_version()
    {
        var vm = new MainViewModel(TestDisks.List);
        var os = Step<AmigaOsViewModel>(vm);
        var software = Step<SoftwareViewModel>(vm);

        os.SelectedOs = os.OsChoices.Single(o => o.Version == "3.2.3");
        Assert.Equal(["Standard", "GlowIcons"], software.IconSets);
        Assert.Equal("GlowIcons", software.SelectedIconSet);
        Assert.Contains(software.Languages, l => l.Name == "Greek");
        software.Languages.Single(l => l.Name == "Greek").IsSelected = true;
        software.Languages.Single(l => l.Name == "German").IsSelected = true;

        os.SelectedOs = os.OsChoices.Single(o => o.Version == "3.1");

        Assert.Equal(["Standard"], software.IconSets);
        Assert.Equal("Standard", software.SelectedIconSet);
        // A language stays ticked when the new version still has it (German), and goes when it doesn't (Greek).
        Assert.True(software.Languages.Single(l => l.Name == "German").IsSelected);
        Assert.DoesNotContain(software.Languages, l => l.Name == "Greek");
        Assert.True(software.Languages.Single(l => l.Name == "English").IsSelected);
        Assert.False(software.Languages.Single(l => l.Name == "English").CanChange);
    }

    [Fact]
    public void Without_the_workbench_install_the_workbench_settings_are_hidden_on_every_page()
    {
        var vm = new MainViewModel(TestDisks.List);
        var os = Step<AmigaOsViewModel>(vm);

        os.InstallOsFiles = false;

        Assert.False(Step<SoftwareViewModel>(vm).InstallOsFiles);
        Assert.False(Step<DisplayViewModel>(vm).InstallOsFiles);
        os.InstallOsFiles = true;
        Assert.True(Step<SoftwareViewModel>(vm).InstallOsFiles);
    }
}

