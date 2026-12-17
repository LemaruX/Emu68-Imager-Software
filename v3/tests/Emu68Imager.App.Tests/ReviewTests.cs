// The Review step: its summary, and the checks Write makes before it searches or downloads anything.
using Avalonia.Headless.XUnit;
using Emu68Imager.App.ViewModels;

namespace Emu68Imager.App.Tests;

public sealed class ReviewTests
{
    private static ReviewViewModel Review(MainViewModel vm) => vm.Steps.OfType<ReviewViewModel>().Single();
    private static DiskLayoutViewModel Disk(MainViewModel vm) => vm.Steps.OfType<DiskLayoutViewModel>().Single();

    [AvaloniaFact]
    public void The_summary_is_filled_when_the_step_is_shown()
    {
        var vm = new MainViewModel(TestDisks.List);
        Disk(vm).SelectedDisk = Disk(vm).Disks[0];

        vm.CurrentStepIndex = vm.Steps.Count - 1;

        var summary = Review(vm).Summary.ToDictionary(s => s.Label, s => s.Value);
        Assert.Contains("Workbench 3.2.3", summary["Workbench"]);
        Assert.StartsWith("MBR · Emu68Boot", summary["Disk"]);
        Assert.Equal(vm.Folders.Kickstarts, summary["Kickstart folder"]);
    }

    [AvaloniaFact]
    public async Task Writing_to_a_disk_is_refused_for_now_and_points_to_the_disk_step()
    {
        var vm = new MainViewModel(TestDisks.List);
        Disk(vm).SelectedDisk = Disk(vm).Disks[0];
        var review = Review(vm);

        await review.WriteCommand.ExecuteAsync(null);

        var problem = Assert.Single(review.Problems);
        Assert.Contains("isn't ready yet", problem.Message);
        Assert.Equal(3, problem.StepIndex);
        Assert.False(review.IsWriting);
    }

    [AvaloniaFact]
    public async Task An_image_needs_a_file_to_save_to()
    {
        var vm = new MainViewModel(TestDisks.List);
        var disk = Disk(vm);
        disk.WriteToDisk = false;
        var review = Review(vm);

        await review.WriteCommand.ExecuteAsync(null);

        Assert.Contains(review.Problems, p => p.Message == "No disk has been set up.");
    }
}
