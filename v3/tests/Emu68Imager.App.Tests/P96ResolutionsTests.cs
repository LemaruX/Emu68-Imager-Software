using Emu68Imager.App.ViewModels;
using Emu68Imager.Core.Display;

namespace Emu68Imager.App.Tests;

public class P96ResolutionsTests
{
    private static DisplayViewModel Rtg()
    {
        var d = new DisplayViewModel();
        d.SelectedOutputType = d.OutputTypes.Single(o => o.Value == "RTG");
        return d;
    }

    [Fact]
    public void Rtg_workbench_modes_are_limited_to_the_included_resolutions()
    {
        var d = Rtg();
        var all = d.WorkbenchScreenModes.Count;
        var editor = new P96ResolutionsViewModel(d.P96, d.WorkbenchResolution);
        var other = editor.Included.First(i => i.Resolution is { Width: 1366, Height: 768 });

        editor.Remove([other]);
        d.ApplyP96(editor.Set);

        Assert.Equal(all - 1, d.WorkbenchScreenModes.Count);
        Assert.DoesNotContain(d.WorkbenchScreenModes, m => m.Mode is { Width: 1366, Height: 768 });
    }

    [Fact]
    public void The_resolution_of_the_chosen_workbench_mode_cant_be_taken_out()
    {
        var d = Rtg();
        var editor = new P96ResolutionsViewModel(d.P96, d.WorkbenchResolution);
        var current = editor.Included.Single(i => i.IsWorkbenchMode);

        editor.Remove([current]);

        Assert.Contains("can't be removed", editor.Problem);
        Assert.Contains(editor.Included, i => i.IsWorkbenchMode);
    }

    [Fact]
    public void Clearing_keeps_only_the_workbench_resolution_and_saving_is_possible()
    {
        var d = Rtg();
        var editor = new P96ResolutionsViewModel(d.P96, d.WorkbenchResolution);

        editor.ClearIncluded();

        Assert.Single(editor.Included);
        Assert.True(editor.CanSave);
        Assert.Contains("[Workbench screen mode]", editor.Included[0].ToString());
    }

    [Fact]
    public void Cancelling_leaves_the_pages_list_alone()
    {
        var d = Rtg();
        var editor = new P96ResolutionsViewModel(d.P96, d.WorkbenchResolution);

        editor.ClearIncluded();

        Assert.Equal(57, d.P96.Included.Count);
    }

    [Fact]
    public void A_custom_resolution_that_is_wrong_says_why()
    {
        var d = Rtg();
        var editor = new P96ResolutionsViewModel(d.P96, null);
        editor.CustomWidth = "100";

        editor.AddCustom();

        Assert.StartsWith("Resolution is too small", editor.Problem);
    }
}
