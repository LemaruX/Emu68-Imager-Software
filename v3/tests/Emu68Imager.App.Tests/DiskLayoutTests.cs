// The Disk layout step: what it asks before throwing work away, and how it follows the
// current imager's rules for the output, the disk type and deleting the default partitions.
using Emu68Imager.App.ViewModels;
using Emu68Imager.Core.Disk;

namespace Emu68Imager.App.Tests;

public class DiskLayoutTests
{
    // Answers every question with the given answer and remembers the titles asked.
    private sealed class Answers(bool ok) : IUserDialogs
    {
        public List<string> Asked { get; } = [];
        public bool Ok { get; set; } = ok;

        public Task<bool> ConfirmAsync(string title, string message)
        {
            Asked.Add(title);
            return Task.FromResult(Ok);
        }

        public Task TellAsync(string title, string message)
        {
            Asked.Add(title);
            return Task.CompletedTask;
        }

        public Task<string?> PickFolderAsync(string title, string startFolder) => Task.FromResult<string?>(null);
        public Task<string?> PickImageFileAsync(string startFolder) => Task.FromResult<string?>(null);
    }

    private static (MainViewModel Main, DiskLayoutViewModel Disk, AmigaOsViewModel Os, Answers Answers) NewPage(bool ok = true)
    {
        var main = new MainViewModel(TestDisks.List);
        var disk = main.Steps.OfType<DiskLayoutViewModel>().Single();
        var answers = new Answers(ok);
        disk.Dialogs = answers;
        return (main, disk, main.Steps.OfType<AmigaOsViewModel>().Single(), answers);
    }

    [Fact]
    public void Choosing_a_disk_sets_up_the_default_partitions()
    {
        var (_, disk, _, answers) = NewPage();
        Assert.False(disk.HasLayout);

        disk.SelectedDisk = TestDisks.SdCard;

        Assert.Equal(["Emu68Boot", "ID 76"], disk.Disk!.Rows.Select(r => r.Name));
        Assert.Equal(["Workbench", "Work"], disk.Amiga!.Rows.Select(r => r.Name));
        Assert.Empty(answers.Asked);
    }

    [Fact]
    public void Deleting_the_default_amiga_partition_asks_and_turns_off_the_OS_install()
    {
        var (_, disk, os, answers) = NewPage(ok: false);
        disk.SelectedDisk = TestDisks.SdCard;
        var host = disk.Disk!.Rows[1].Partition;
        disk.Disk.Select(host);

        disk.DeleteDiskPartitionCommand.Execute(null);
        Assert.Equal(["Deleting Default Amiga Partition"], answers.Asked);
        Assert.Contains(host, disk.Layout!.Area.Partitions);   // cancelled
        Assert.True(os.InstallOsFiles);

        answers.Ok = true;
        disk.DeleteDiskPartitionCommand.Execute(null);
        Assert.DoesNotContain(host, disk.Layout.Area.Partitions);
        Assert.False(os.InstallOsFiles);
        Assert.False(disk.HasAmiga);
    }

    [Fact]
    public void The_boot_partition_cant_be_deleted()
    {
        var (_, disk, _, _) = NewPage();
        disk.SelectedDisk = TestDisks.SdCard;
        disk.Disk!.Select(disk.Disk.Rows[0].Partition);

        disk.DeleteDiskPartitionCommand.Execute(null);

        Assert.Equal("MBR Partition is default partition. Cannot delete.", disk.Disk.Message);
        Assert.Equal(2, disk.Disk.Rows.Count);
    }

    [Fact]
    public void Deleting_the_Workbench_partition_always_asks()
    {
        var (_, disk, os, answers) = NewPage();
        disk.SelectedDisk = TestDisks.SdCard;
        os.InstallOsFiles = false;
        disk.Amiga!.Select(disk.Amiga.Rows[0].Partition);

        disk.DeleteAmigaPartitionCommand.Execute(null);

        Assert.Equal(["Default Amiga partition selected for deletion"], answers.Asked);
        Assert.Equal(["Work"], disk.Amiga.Rows.Select(r => r.Name));
    }

    [Fact]
    public void Changing_the_disk_type_asks_and_cancel_puts_it_back()
    {
        var (_, disk, _, answers) = NewPage(ok: false);
        disk.SelectedDisk = TestDisks.SdCard;
        var mbr = disk.SelectedDiskType;

        disk.SelectedDiskType = disk.DiskTypes.Single(t => t.Type == DiskType.Gpt);

        Assert.Equal(["Changing Disk Type"], answers.Asked);
        Assert.Equal(mbr, disk.SelectedDiskType);
        Assert.Equal(DiskType.Mbr, disk.Layout!.Type);

        answers.Ok = true;
        disk.SelectedDiskType = disk.DiskTypes.Single(t => t.Type == DiskType.Gpt);
        Assert.Equal(["Emu68Boot", "Shared", "Amiga"], disk.Disk!.Rows.Select(r => r.Name));
    }

    [Fact]
    public void Changing_to_an_image_asks_and_starts_again()
    {
        var (_, disk, _, answers) = NewPage();
        disk.SelectedDisk = TestDisks.SdCard;

        disk.WriteToDisk = false;

        Assert.Equal(["Changing Output Device"], answers.Asked);
        Assert.False(disk.HasLayout);
        Assert.True(disk.CanSetImageSize);
    }

    [Fact]
    public void An_image_size_is_set_once()
    {
        var (_, disk, _, _) = NewPage();
        disk.WriteToDisk = false;

        disk.ImageSize.Text = "lots";
        disk.SetImageSizeCommand.Execute(null);
        Assert.Equal("Size of image must be a number!", disk.ImageMessage);

        disk.ImageSize.Text = "8";
        disk.SetImageSizeCommand.Execute(null);
        Assert.True(disk.HasLayout);
        Assert.Equal(8L * 1024 * 1024 * 1024, disk.Layout!.DiskSizeBytes);
        Assert.False(disk.CanSetImageSize);
    }

    [Fact]
    public void A_disk_too_small_for_the_partitions_asks_before_starting_again()
    {
        var (_, disk, _, answers) = NewPage(ok: false);
        disk.SelectedDisk = TestDisks.SdCard;

        disk.SelectedDisk = TestDisks.SmallCard;

        Assert.Equal(["Disk Too Small"], answers.Asked);
        Assert.Equal(TestDisks.SdCard, disk.SelectedDisk);
    }

    [Fact]
    public void Partitions_are_added_where_asked_with_the_current_imagers_names()
    {
        var (_, disk, _, _) = NewPage();
        disk.SelectedDisk = TestDisks.SdCard;
        var work = disk.Amiga!.Rows[1];
        work.SizeText = "2 GiB";

        disk.AmigaAddSize.Text = "1";
        disk.AddAmigaPartitionCommand.Execute(null);

        Assert.Equal(["Workbench", "Work", "Work_1"], disk.Amiga.Rows.Select(r => r.Name));
        Assert.Equal("SDH2", disk.AmigaDetails!.DeviceName);   // the new partition is selected
        Assert.StartsWith("From ", disk.AmigaAddHint);
    }

    [Fact]
    public void A_value_the_current_imager_refuses_is_kept_but_marked()
    {
        var (_, disk, _, _) = NewPage();
        disk.SelectedDisk = TestDisks.SdCard;
        disk.Amiga!.Select(disk.Amiga.Rows[1].Partition);
        var work = disk.AmigaDetails!;

        work.Priority = "-1";
        work.MaxTransfer = "0x1FE00";

        Assert.True(work.PriorityIsInvalid);
        Assert.Equal("-1", work.Priority);
        Assert.True(work.MaxTransferIsInvalid);   // 7 characters
        Assert.False(disk.Amiga.Rows[0].Partition.Amiga!.CanRenameDevice);   // Workbench keeps SDH0
    }
}

public class Emu68VersionWarningTests
{
    [Fact]
    public void A_version_that_isnt_the_sheets_default_shows_the_test_version_warning()
    {
        var os = new AmigaOsViewModel();
        Assert.False(os.IsTestEmu68Version);   // the default release

        os.SelectedEmu68Version = os.Emu68Versions.First(v => v.Value != "Release");

        Assert.True(os.IsTestEmu68Version);
    }
}
