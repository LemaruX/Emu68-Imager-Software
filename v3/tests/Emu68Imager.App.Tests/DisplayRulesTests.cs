// The Display page only offers screen modes and colour depths that exist, as the current
// imager does.
using Emu68Imager.App.ViewModels;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.App.Tests;

public sealed class DisplayRulesTests
{
    private static Choice Output(DisplayViewModel d, string value) => d.OutputTypes.Single(o => o.Value == value);
    private static Choice Pi(DisplayViewModel d, string name) => d.PiScreenModes.Single(m => m.Value == name);
    private static WorkbenchModeChoice Wb(DisplayViewModel d, string name) =>
        d.WorkbenchScreenModes.Single(m => m.Mode.FriendlyName == name);

    [Fact]
    public void It_starts_as_the_current_imager_does()
    {
        var d = new DisplayViewModel();

        Assert.Equal("Automatic", d.SelectedPiScreenMode.Label);
        Assert.Equal("Native", d.SelectedOutputType.Value);
        Assert.Equal("PAL:High Res. (640*256)", d.SelectedWorkbenchScreenMode?.Mode.FriendlyName);
        Assert.Equal(3, d.SelectedDepth?.Bits);
    }

    [Fact]
    public void Native_colours_go_up_to_256_and_say_which_amigas_can_show_them()
    {
        var d = new DisplayViewModel();
        d.SelectedWorkbenchScreenMode = Wb(d, "PAL:High Res. (640*256)");

        Assert.True(d.CanChooseDepth);
        Assert.Equal(
        [
            "2 colours (1-bit) · all Amigas (OCS, ECS and AGA)",
            "4 colours (2-bit) · all Amigas (OCS, ECS and AGA)",
            "8 colours (3-bit) · all Amigas (OCS, ECS and AGA)",
            "16 colours (4-bit) · ECS or AGA",
            "32 colours (5-bit) · AGA only",
            "64 colours (6-bit) · AGA only",
            "128 colours (7-bit) · AGA only",
            "256 colours (8-bit) · AGA only",
        ], d.DepthOptions.Select(o => o.Label));
    }

    [Fact]
    public void Choosing_a_workbench_mode_sets_its_default_depth()
    {
        var d = new DisplayViewModel();
        d.SelectedDepth = d.DepthOptions.Last();

        d.SelectedWorkbenchScreenMode = Wb(d, "PAL:Super-High Res. (1280*256)");

        Assert.Equal(2, d.SelectedDepth?.Bits);
        Assert.Contains("ECS or AGA", d.SelectedWorkbenchScreenMode.ToString());
    }

    [Fact]
    public void Rtg_offers_only_rtg_modes_that_fit_the_pi_screen_and_the_picasso96_depths()
    {
        var d = new DisplayViewModel();
        d.SelectedPiScreenMode = Pi(d, "1280*720-60");
        d.SelectedOutputType = Output(d, "RTG");

        Assert.Equal(["VideoCore:800x600 32bit BGRA (800*600)", "VideoCore:1280x720 32bit BGRA (1280*720)"],
            d.WorkbenchScreenModes.Select(m => m.Mode.FriendlyName));
        Assert.Equal("VideoCore:1280x720 32bit BGRA (1280*720)", d.SelectedWorkbenchScreenMode?.Mode.FriendlyName);
        Assert.True(d.CanChooseDepth);
        Assert.Equal(
        [
            "256 colours (8-bit)",
            "65,536 colours (16-bit)",
            "16.7 million colours (24-bit)",
        ], d.DepthOptions.Select(o => o.Label));
        Assert.Equal(24, d.SelectedDepth?.Bits);
    }

    [Fact]
    public void A_smaller_pi_mode_replaces_an_rtg_mode_that_no_longer_fits()
    {
        var d = new DisplayViewModel();
        d.SelectedOutputType = Output(d, "RTG");
        d.SelectedWorkbenchScreenMode = Wb(d, "VideoCore:1920x1080 32bit BGRA (1920*1080)");

        d.SelectedPiScreenMode = Pi(d, "800*600-60");

        Assert.Equal("VideoCore:800x600 32bit BGRA (800*600)", d.SelectedWorkbenchScreenMode?.Mode.FriendlyName);
    }

    [Fact]
    public void A_mode_that_still_fits_keeps_its_depth()
    {
        var d = new DisplayViewModel();
        d.SelectedDepth = d.DepthOptions.Single(o => o.Bits == 5);

        d.SelectedPiScreenMode = Pi(d, "1280*720-60"); // native modes don't depend on the Pi mode

        Assert.Equal("PAL:High Res. (640*256)", d.SelectedWorkbenchScreenMode?.Mode.FriendlyName);
        Assert.Equal(5, d.SelectedDepth?.Bits);
    }

    [Fact]
    public void Unicam_needs_rtg()
    {
        var d = new DisplayViewModel();
        Assert.False(d.UnicamAvailable);

        d.SelectedOutputType = Output(d, "RTG");
        d.UnicamEnabled = true;
        d.SelectedOutputType = Output(d, "Native");

        Assert.False(d.UnicamEnabled);
        Assert.False(d.UnicamAvailable);
    }

    [Fact]
    public void A_custom_mode_needs_a_resolution_in_range_before_workbench_modes_are_offered()
    {
        var d = new DisplayViewModel();
        d.SelectedOutputType = Output(d, "RTG");
        d.SelectedPiScreenMode = Pi(d, "Custom");

        Assert.Equal("Enter a width from 800 to 3840, a height from 600 to 2160 and a frame rate from 24 to 120.", d.CustomProblem);
        Assert.Equal("Set the custom resolution first.", d.WorkbenchProblem);
        Assert.Empty(d.WorkbenchScreenModes);

        d.CustomWidth = "1366";
        d.CustomHeight = "768";
        d.CustomFramerate = "60";

        Assert.Null(d.CustomProblem);
        Assert.Null(d.WorkbenchProblem);
        Assert.Equal("VideoCore:1366x768 32bit BGRA (1366*768)", d.SelectedWorkbenchScreenMode?.Mode.FriendlyName);
    }

    [Fact]
    public void A_custom_mode_saves_the_words_the_current_imager_uses()
    {
        var d = new DisplayViewModel();
        d.SelectedPiScreenMode = Pi(d, "Custom");
        d.CustomWidth = "1920";
        d.CustomHeight = "1080";
        d.CustomFramerate = "50";
        d.CustomScan = d.CustomScanChoices[1];
        d.CustomBlanking = d.CustomBlankingChoices[1];
        d.CustomMargins = d.CustomMarginChoices[1];
        var file = SettingsFile.CreateNew();

        d.SaveSettings(file);

        Assert.Equal("Custom", file.Get("ScreenModetoUse"));
        Assert.Equal("Custom ScreenMode", file.Get("ScreenModetoUseFriendlyName"));
        Assert.Equal("16:9", file.Get("CustomScreenMode_Aspect"));
        Assert.Equal("Interlace", file.Get("CustomScreenMode_Interlace"));
        Assert.Equal("Reduced", file.Get("CustomScreenMode_RB"));
        Assert.Equal("Enabled", file.Get("CustomScreenMode_Margins"));
    }

    [Fact]
    public void Impossible_values_in_a_file_are_replaced_and_reported()
    {
        var file = SettingsFile.CreateNew();
        file.Set("ScreenModetoUse", "640*480-60");
        file.Set("ScreenModeType", "Native");
        file.Set("ScreenModetoUseWB", "PAL:Super-High Res. (1280*256)");
        file.Set("ScreenModeWBColourDepth", "12");
        var warnings = new List<string>();
        var d = new DisplayViewModel();

        d.LoadSettings(file, warnings);

        Assert.Equal("Automatic", d.SelectedPiScreenMode.Label);
        Assert.Equal("PAL:Super-High Res. (1280*256)", d.SelectedWorkbenchScreenMode?.Mode.FriendlyName);
        Assert.Equal(2, d.SelectedDepth?.Bits);
        Assert.Equal(
        [
            "The Raspberry Pi screen mode \"640*480-60\" isn't one the imager offers, so Automatic is used.",
            "12-bit colour isn't possible in PAL:Super-High Res. (1280*256), so 2-bit is used.",
        ], warnings);
    }

    [Fact]
    public void An_rtg_depth_of_32_from_an_older_file_becomes_24()
    {
        // The current imager offers 32 for RTG, but a Workbench screen can't be 32 deep.
        var file = SettingsFile.CreateNew();
        file.Set("ScreenModeType", "RTG");
        file.Set("ScreenModetoUseWB", "VideoCore:1920x1080 32bit BGRA (1920*1080)");
        file.Set("ScreenModeWBColourDepth", "32");
        var warnings = new List<string>();
        var d = new DisplayViewModel();

        d.LoadSettings(file, warnings);

        Assert.Equal(24, d.SelectedDepth?.Bits);
        Assert.Equal(["32-bit colour isn't possible in VideoCore:1920x1080 32bit BGRA (1920*1080), so 24-bit is used."], warnings);
    }
}
