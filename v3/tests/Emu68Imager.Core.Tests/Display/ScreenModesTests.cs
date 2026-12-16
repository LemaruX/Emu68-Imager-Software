// The screen mode rules against the copy of the real input data kept with v3.
using Emu68Imager.Core.Display;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.Display;

public class ScreenModesTests
{
    private static readonly ScreenModes Modes = ScreenModes.FromSheet(InputDataSheet.LoadSnapshot());

    private static WorkbenchScreenMode Wb(string name) => Modes.WorkbenchModes.Single(m => m.FriendlyName == name);

    [Fact]
    public void The_pi_modes_start_with_automatic_and_leave_out_rows_not_included()
    {
        Assert.Equal("Auto", Modes.PiModes[0].Name);
        Assert.Equal("Automatic", Modes.PiModes[0].FriendlyName);
        Assert.True(Modes.PiModes[0].IsAutomatic);
        Assert.Contains(Modes.PiModes, m => m is { Name: "1920*1080-60", FriendlyName: "1080p 60hz", Width: 1920, Height: 1080 });
        // The experimental 2560x1440 mode has Include FALSE.
        Assert.DoesNotContain(Modes.PiModes, m => m.Width == 2560);
        Assert.Equal(12, Modes.PiModes.Count);
    }

    [Fact]
    public void Native_output_offers_the_24_chipset_modes_and_rtg_the_7_rtg_modes()
    {
        Assert.Equal(24, Modes.WorkbenchModesFor(rtg: false, null, null).Count);
        Assert.Equal(7, Modes.WorkbenchModesFor(rtg: true, null, null).Count);
    }

    [Fact]
    public void Rtg_modes_must_fit_in_the_pi_screen()
    {
        var modes = Modes.WorkbenchModesFor(rtg: true, 1280, 720);

        Assert.Equal(["VideoCore:1280x720 32bit BGRA (1280*720)", "VideoCore:800x600 32bit BGRA (800*600)"],
            modes.Select(m => m.FriendlyName).Order());
    }

    [Fact]
    public void A_native_mode_offers_every_depth_up_to_aga_with_the_chipsets_that_can_show_it()
    {
        var mode = Wb("PAL:High Res. (640*256)");

        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], mode.Depths);
        Assert.Equal([Chipset.Ocs, Chipset.Ecs, Chipset.Aga], mode.ChipsetsFor(3));
        Assert.Equal([Chipset.Ecs, Chipset.Aga], mode.ChipsetsFor(4));
        Assert.Equal([Chipset.Aga], mode.ChipsetsFor(5));
        Assert.Equal(3, mode.DefaultDepth);
    }

    [Fact]
    public void Modes_that_dont_exist_on_older_chipsets_say_so()
    {
        var superHires = Wb("PAL:Super-High Res. (1280*256)");
        Assert.Equal([Chipset.Ecs, Chipset.Aga], superHires.ChipsetsFor(2));
        Assert.Equal([Chipset.Aga], superHires.ChipsetsFor(3));
        Assert.Equal("ECS or AGA", superHires.ChipsetText);

        var dblpal = Wb("DBLPAL:High Res. (640*256)");
        Assert.Equal([Chipset.Aga], dblpal.ChipsetsFor(1));
        Assert.Equal("AGA only", dblpal.ChipsetText);

        Assert.Equal("all Amigas (OCS, ECS and AGA)", Wb("PAL:Low Res. (320*256)").ChipsetText);
    }

    [Fact]
    public void Rtg_modes_have_only_their_default_depth_of_24_bit()
    {
        // In Picasso96 the depth comes with the mode; these are the 32bit BGRA modes, 24 deep.
        var mode = Wb("VideoCore:1920x1080 32bit BGRA (1920*1080)");

        Assert.Equal([24], mode.Depths);
        Assert.Equal(24, mode.DefaultDepth);
        Assert.Empty(mode.ChipsetsFor(24));
    }

    [Fact]
    public void The_default_mode_is_the_one_marked_default_or_for_a_fixed_pi_mode_the_largest_rtg_mode_that_fits()
    {
        Assert.Equal("PAL:High Res. (640*256)",
            ScreenModes.DefaultFrom(Modes.WorkbenchModesFor(false, null, null), rtg: false, piIsAutomatic: true)?.FriendlyName);
        Assert.Equal("VideoCore:1280x720 32bit BGRA (1280*720)",
            ScreenModes.DefaultFrom(Modes.WorkbenchModesFor(true, null, null), rtg: true, piIsAutomatic: true)?.FriendlyName);
        Assert.Equal("VideoCore:1920x1080 32bit BGRA (1920*1080)",
            ScreenModes.DefaultFrom(Modes.WorkbenchModesFor(true, 1920, 1080), rtg: true, piIsAutomatic: false)?.FriendlyName);
    }

    [Theory]
    [InlineData(1, "2")]
    [InlineData(8, "256")]
    [InlineData(16, "65,536")]
    [InlineData(24, "16.7 million")]
    [InlineData(32, "16.7 million")]
    public void Colour_counts_read_naturally(int bits, string expected) =>
        Assert.Equal(expected, ScreenModes.ColourCount(bits));

    [Fact]
    public void Rows_outside_the_imagers_version_are_left_out()
    {
        var text = "#START_T\nInclude;MinimumInstallerVersion;InstallerVersionLessThan;Name\n" +
                   "TRUE;1.0;9.9;kept\nTRUE;2.4;9.9;too new\nTRUE;1.0;2.3;too old\nfalse;1.0;9.9;not included\n\n";

        var rows = InputDataSheet.Parse(text, new Version(2, 3))["T"];

        Assert.Equal(["kept"], rows.Select(r => r["Name"]));
    }
}
