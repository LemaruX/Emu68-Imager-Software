// The notes and extra summary lines the current imager shows before it runs (Get-OptionsBeforeRunningImage).
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.Core.Tests.Install;

public sealed class PreRunInfoTests
{
    private static readonly InputDataSheet Sheet = InputDataSheet.LoadSnapshot();

    private static SettingsFile Choices(string emu68 = "Release", string mode = "DBLNTSC:High Res. Laced (640*800)", int depth = 2,
        string type = "Native", bool usb = false)
    {
        var f = SettingsFile.CreateNew();
        f.SetBool("InstallOSFiles", true);
        f.Set("Emu68VersionType", emu68);
        f.Set("ScreenModeType", type);
        f.Set("ScreenModetoUseWB", mode);
        f.SetInt("ScreenModeWBColourDepth", depth);
        f.SetBool("EnableUSBStack", usb);
        return f;
    }

    [Fact]
    public void The_beta_has_the_sheets_message_and_the_release_has_none()
    {
        Assert.DoesNotContain(PreRunInfo.Notes(Sheet, Choices("Release")), n => n.Contains("beta"));
        Assert.Contains("You have selected Emu68 1.1 beta. This is still in development and there may be issues",
            PreRunInfo.Notes(Sheet, Choices("WIP")));
    }

    [Theory]
    [InlineData("DBLNTSC:High Res. Laced (640*800)", 2, "ECS")]    // fits ECS at 2 bits
    [InlineData("DBLNTSC:High Res. Laced (640*800)", 4, "AGA")]    // deeper than ECS allows
    [InlineData("DBLNTSC:High Res. (640*200)", 4, "AGA")]          // an AGA mode
    public void The_screen_mode_note_names_the_oldest_Amiga_that_can_show_it(string mode, int depth, string chipset)
    {
        Assert.Equal(chipset, PreRunInfo.ChipsetMinimum(Sheet, Choices(mode: mode, depth: depth)));
        Assert.Contains(PreRunInfo.Notes(Sheet, Choices(mode: mode, depth: depth)), n => n.StartsWith($"{chipset} screenmode chosen"));
    }

    [Fact]
    public void An_RTG_mode_says_to_connect_a_monitor()
    {
        var rtg = Sheet["ScreenModesWB"].First(r => r.GetBool("RTG"))["FriendlyName"];
        Assert.Contains(PreRunInfo.Notes(Sheet, Choices(mode: rtg, type: "RTG")), n => n.Contains("HDMI port"));
    }

    [Fact]
    public void USB_has_a_note_only_when_enabled_and_no_screen_note_without_Workbench()
    {
        Assert.Contains(PreRunInfo.Notes(Sheet, Choices(usb: true)), n => n.StartsWith("You have enabled USB"));
        Assert.DoesNotContain(PreRunInfo.Notes(Sheet, Choices(usb: false)), n => n.StartsWith("You have enabled USB"));
        var bootOnly = Choices();
        bootOnly.SetBool("InstallOSFiles", false);
        Assert.DoesNotContain(PreRunInfo.Notes(Sheet, bootOnly), n => n.Contains("screenmode chosen"));
        Assert.Empty(PreRunInfo.Details(Sheet, null, bootOnly, "nowhere"));
    }

    [Fact]
    public void The_details_never_show_the_password_and_say_when_wifi_is_half_set()
    {
        var f = Choices("WIP");
        f.Set("SSID", "home");
        f.Set("WifiPassword", "secret");
        var rows = PreRunInfo.Details(Sheet, null, f, "nowhere").ToDictionary(r => r.Label, r => r.Value);
        Assert.Equal("home (password set)", rows["Wi-Fi"]);
        Assert.DoesNotContain(rows.Values, v => v.Contains("secret"));
        Assert.Contains("Hardware options", rows.Keys);

        f.Set("WifiPassword", "");
        Assert.StartsWith("Not used", PreRunInfo.Details(Sheet, null, f, "nowhere").First(r => r.Label == "Wi-Fi").Value);

        var release = PreRunInfo.Details(Sheet, null, Choices("Release"), "nowhere").Select(r => r.Label).ToList();
        Assert.DoesNotContain("Hardware options", release);
        Assert.DoesNotContain("USB", release);
    }
}
