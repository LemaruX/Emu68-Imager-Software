using Emu68Imager.Core.Display;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.Display;

public class P96ResolutionsTests
{
    private static P96ResolutionSet NewSet() => P96ResolutionSet.FromSheet(InputDataSheet.LoadSnapshot());

    [Fact]
    public void It_starts_with_the_presets_the_table_selects()
    {
        var set = NewSet();

        Assert.Equal(57, set.Included.Count);
        Assert.True(set.Included.Count + set.Available.Count() == set.Presets.Count);
        Assert.True(set.IsIncluded(1280, 720));
        Assert.Contains(set.Available, r => r is { Width: 1920, Height: 1440 });
    }

    [Fact]
    public void Every_workbench_rtg_mode_is_in_the_default_list()
    {
        var set = NewSet();
        var modes = ScreenModes.FromSheet(InputDataSheet.LoadSnapshot()).WorkbenchModesFor(rtg: true, null, null);

        Assert.All(modes, m => Assert.True(set.IsIncluded(m.Width, m.Height), m.FriendlyName));
    }

    [Fact]
    public void The_workbench_resolution_cant_be_removed_but_others_can()
    {
        var set = NewSet();
        var keep = (1280, 720);
        var wb = set.Included.First(r => r.Width == 1280 && r.Height == 720);
        var other = set.Included.First(r => r.Width == 640 && r.Height == 480);

        Assert.False(set.Remove([other, wb], keep));
        Assert.True(set.IsIncluded(640, 480));
        Assert.True(set.Remove([other], keep));
        Assert.False(set.IsIncluded(640, 480));
        Assert.Contains(set.Available, r => r.Width == 640 && r.Height == 480);
    }

    [Fact]
    public void Clearing_leaves_only_the_workbench_resolution_and_reset_brings_the_rest_back()
    {
        var set = NewSet();

        set.Clear((1280, 720));
        Assert.Single(set.Included);
        Assert.True(set.IsIncluded(1280, 720));

        set.Reset((1280, 720));
        Assert.Equal(57, set.Included.Count);
    }

    [Fact]
    public void Reset_keeps_a_workbench_resolution_that_isnt_a_default()
    {
        var set = NewSet();
        var extra = set.Available.First(r => r.Width == 1920 && r.Height == 1440);
        set.Add([extra]);

        set.Reset((1920, 1440));

        Assert.True(set.IsIncluded(1920, 1440));
    }

    [Theory]
    [InlineData("abc", "480", "Width and Height must be valid whole numbers.")]
    [InlineData("0", "480", "Width and Height must be greater than zero.")]
    [InlineData("300", "480", "Resolution is too small. Minimum supported resolution is 320x200.")]
    [InlineData("9000", "480", "Resolution is too large. Maximum supported resolution is 8192x8192.")]
    [InlineData("1280", "720", "This resolution already exists in the Available Presets. Please select it from the preset list instead.")]
    public void Custom_resolutions_are_checked(string width, string height, string problem)
    {
        var set = NewSet();
        var before = set.Included.Count;

        Assert.Equal(problem, set.AddCustom(width, height));
        Assert.Equal(before, set.Included.Count);
    }

    [Fact]
    public void A_custom_resolution_is_added_once()
    {
        var set = NewSet();

        Assert.Null(set.AddCustom(" 1000 ", "700"));
        Assert.True(set.IsIncluded(1000, 700));
        Assert.Equal("1000x700 [Custom]", set.Included[^1].Display);
        Assert.Equal("This resolution is already included in the target list.", set.AddCustom("1000", "700"));
    }

    [Fact]
    public void A_copy_can_be_changed_without_changing_the_original()
    {
        var set = NewSet();
        var copy = set.Clone();

        copy.Clear(null);

        Assert.Empty(copy.Included);
        Assert.Equal(57, set.Included.Count);
    }
}
