// The disk rules, checked against numbers worked out by hand from the current imager's code
// (Set-InitialDiskValues, Add-GUIPartitiontoGPTMBRDisk and friends) and the sheet's values.
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Settings;
using static Emu68Imager.Core.Disk.ByteSize;

namespace Emu68Imager.Core.Tests.Disk;

public class PartitionAreaTests
{
    private static readonly InputDataSheet Sheet = InputDataSheet.LoadSnapshot();
    private static DiskSetup Mbr => DiskSetup.For(DiskType.Mbr, Sheet);
    private static DiskSetup Gpt => DiskSetup.For(DiskType.Gpt, Sheet);
    private const long Cylinder = 516096;

    [Fact]
    public void A_new_16GiB_MBR_disk_is_set_up_as_the_current_imager_does()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);

        Assert.Equal(1048576 + 50688, disk.OverheadBytes);
        Assert.Collection(disk.Area.Partitions,
            p => Assert.Equal(("FAT32", "Emu68Boot", 0L, 1 * GiB), (p.Code, p.VolumeName, p.StartBytes, p.SizeBytes)),
            p => Assert.Equal(("ID76", 1 * GiB, 16105028096L), (p.Code, p.StartBytes, p.SizeBytes)));

        var amiga = disk.Area.Partitions[1].Children!;
        Assert.Equal(31203 * Cylinder, amiga.SizeBytes);              // whole cylinders after the RDB
        Assert.Collection(amiga.Partitions,
            p =>
            {
                Assert.Equal((0L, 2080 * Cylinder), (p.StartBytes, p.SizeBytes));   // host / 15, in whole cylinders
                Assert.Equal(("SDH0", "Workbench", "PFS\\3", "1", "TRUE", "FALSE", "300", "0xffffff", "0x7ffffffe"),
                    (p.Amiga!.DeviceName, p.Amiga.VolumeName, p.Amiga.DosType, p.Amiga.Priority, p.Amiga.Bootable,
                     p.Amiga.NoMount, p.Amiga.Buffers, p.Amiga.MaxTransfer, p.Amiga.Mask));
            },
            p =>
            {
                Assert.Equal((2080 * Cylinder, 29123 * Cylinder), (p.StartBytes, p.SizeBytes));
                Assert.Equal(("SDH1", "Work", "99", "FALSE"), (p.Amiga!.DeviceName, p.Amiga.VolumeName, p.Amiga.Priority, p.Amiga.Bootable));
            });
    }

    [Fact]
    public void A_new_GPT_disk_has_system_shared_data_and_amiga_partitions()
    {
        var disk = DiskLayout.CreateDefault(Gpt, 16 * GiB);

        Assert.Collection(disk.Area.Partitions,
            p => Assert.Equal(("System", 0L, 200 * MiB), (p.Code, p.StartBytes, p.SizeBytes)),
            p => Assert.Equal(("Data", "Shared", 200 * MiB, 1 * GiB), (p.Code, p.VolumeName, p.StartBytes, p.SizeBytes)),
            p => Assert.Equal(("Amiga", 15895312896L), (p.Code, p.SizeBytes)));
    }

    [Fact]
    public void Work_is_split_when_it_would_be_over_the_largest_partition_size()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 256 * GiB);
        var amiga = disk.Area.Partitions[1].Children!;

        Assert.Equal(["Workbench", "Work_1", "Work_2", "Work_3"], amiga.Partitions.Select(p => p.Amiga!.VolumeName));
        Assert.Equal(["SDH0", "SDH1", "SDH2", "SDH3"], amiga.Partitions.Select(p => p.Amiga!.DeviceName));
        Assert.All(amiga.Partitions, p => Assert.True(p.SizeBytes <= Mbr.Work.MaximumSizeBytes));
        Assert.True(amiga.UsedBytes <= amiga.SizeBytes);
    }

    [Fact]
    public void What_can_be_deleted_moved_and_renamed_follows_the_current_imager()
    {
        var disk = DiskLayout.CreateDefault(Gpt, 16 * GiB);
        var (system, data, host) = (disk.Area.Partitions[0], disk.Area.Partitions[1], disk.Area.Partitions[2]);
        var (workbench, work) = (host.Children!.Partitions[0], host.Children.Partitions[1]);

        Assert.False(system.CanDelete || system.CanMove || system.CanResizeStart || system.CanRenameVolume);
        Assert.False(data.CanDelete || data.CanMove || data.CanRenameVolume);
        Assert.True(host.CanDelete && host.CanMove);
        Assert.False(disk.Area.Remove(system));

        Assert.True(DiskLayout.DeletingRemovesWorkbench(host));
        Assert.True(DiskLayout.DeletingRemovesWorkbench(workbench));
        Assert.False(DiskLayout.DeletingRemovesWorkbench(work));

        Assert.False(workbench.CanImportFiles || workbench.Amiga!.CanRenameDevice || workbench.Amiga.CanChangeBootable);
        Assert.True(work.CanImportFiles && work.Amiga!.CanRenameDevice && work.Amiga.CanChangeBootable);
    }

    [Fact]
    public void Shared_FAT32_partitions_are_added_with_the_next_free_name_up_to_four_on_MBR()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);
        var host = disk.Area.Partitions[1];
        Assert.Equal("Insufficient freespace to create partition!", disk.CanAddDiskPartition(Fat(disk), AddPosition.AtEnd, null));

        host.Children!.Resize(host.Children.Partitions[1], 1 * GiB);
        disk.Area.Resize(host, 4 * GiB);
        var first = disk.AddDiskPartition(Fat(disk), AddPosition.AtEnd, null, 2 * GiB)!;
        var second = disk.AddDiskPartition(Fat(disk), AddPosition.AtEnd, null, 2 * GiB)!;

        Assert.Equal(("Shared_1", "FAT32", false), (first.VolumeName, first.Code, first.IsDefault));
        Assert.Equal("Shared_2", second.VolumeName);
        Assert.Equal(first.EndBytes, second.StartBytes);
        Assert.True(first.CanRenameVolume && first.CanDelete);
        Assert.Equal("You have reached the maximum number of partitions allowed (4). Cannot create partition!",
            disk.CanAddDiskPartition(Fat(disk), AddPosition.AtEnd, null));
    }

    [Fact]
    public void A_partition_added_left_of_the_selected_one_ends_where_it_starts()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);
        var host = disk.Area.Partitions[1];
        host.Children!.Resize(host.Children.Partitions[1], 1 * GiB);
        disk.Area.Resize(host, 4 * GiB);
        disk.Area.Move(host, disk.Area.SizeBytes - 4 * GiB);

        Assert.Equal("You must select a partition!", disk.CanAddDiskPartition(Fat(disk), AddPosition.LeftOfSelected, null));
        var added = disk.AddDiskPartition(Fat(disk), AddPosition.LeftOfSelected, host, 1 * GiB)!;

        Assert.Equal(host.StartBytes, added.EndBytes);
    }

    [Fact]
    public void New_amiga_partitions_get_the_next_free_device_and_volume_and_whole_cylinders()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);
        var host = disk.Area.Partitions[1];
        host.Children!.Resize(host.Children.Partitions[1], 1 * GiB);

        var added = disk.AddAmigaPartition(host, AddPosition.AtEnd, null, 1 * GiB + 12345)!;

        Assert.Equal(("SDH2", "Work_1", "99", "PFS\\3"), (added.Amiga!.DeviceName, added.Amiga.VolumeName, added.Amiga.Priority, added.Amiga.DosType));
        Assert.Equal(0, added.SizeBytes % Cylinder);
        Assert.Equal("WPF_DP_Partition_MBR_2_AmigaDisk_Partition_3", added.SaveName);

        // A gap in the device numbers is filled first.
        host.Children.Remove(host.Children.Partitions[1]);   // SDH1, Work
        var next = disk.AddAmigaPartition(host, AddPosition.AtEnd, null, 1 * GiB)!;
        Assert.Equal(("SDH1", "Work"), (next.Amiga!.DeviceName, next.Amiga.VolumeName));
    }

    [Fact]
    public void Amiga_partitions_keep_between_the_smallest_and_largest_size()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);
        var amiga = disk.Area.Partitions[1].Children!;
        var work = amiga.Partitions[1];

        Assert.Equal(21 * Cylinder, amiga.Resize(work, 1));   // 10 MiB, rounded up to whole cylinders
        Assert.Equal(0, amiga.Resize(work, 5 * GiB + 99) % Cylinder);
    }

    [Fact]
    public void An_amiga_host_packs_its_partitions_when_resized()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);
        var host = disk.Area.Partitions[1];
        var amiga = host.Children!;
        amiga.Resize(amiga.Partitions[1], 1 * GiB);
        amiga.Move(amiga.Partitions[1], amiga.SizeBytes - amiga.Partitions[1].SizeBytes);

        disk.Area.Resize(host, 8 * GiB);

        Assert.Equal(amiga.Partitions[0].EndBytes, amiga.Partitions[1].StartBytes);   // packed
        Assert.Equal(amiga.SizeBytes, amiga.Partitions[1].EndBytes);                   // it reached the end, so it grew
    }

    [Fact]
    public void Shrinking_an_amiga_host_shrinks_the_last_amiga_partition_first()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);
        var host = disk.Area.Partitions[1];
        var (workbench, work) = (host.Children!.Partitions[0], host.Children.Partitions[1]);
        long workbenchSize = workbench.SizeBytes;

        disk.Area.Resize(host, 4 * GiB);

        Assert.Equal(workbenchSize, workbench.SizeBytes);
        Assert.Equal(host.Children.SizeBytes, work.EndBytes);   // Work fills what is left
        Assert.Equal(DiskSetup.AmigaSpaceIn(4 * GiB), host.Children.SizeBytes);

        // At its smallest (the sheet's 35 MiB) Work gives up all it can, then Workbench what is still needed.
        disk.Area.Resize(host, 1);
        Assert.Equal(36700160, host.SizeBytes);
        Assert.Equal(21 * Cylinder, work.SizeBytes);
        Assert.Equal(48 * Cylinder, workbench.SizeBytes);   // 69 whole cylinders after the RDB, less Work's 21
    }

    [Fact]
    public void Growing_an_amiga_host_grows_the_last_amiga_partition_when_it_reached_the_end()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);
        var host = disk.Area.Partitions[1];
        disk.Area.Resize(host, 4 * GiB);
        var work = host.Children!.Partitions[1];

        disk.Area.Resize(host, 10 * GiB);

        Assert.Equal(host.Children.SizeBytes, work.EndBytes);
        Assert.Equal(DiskSetup.AmigaSpaceIn(10 * GiB), host.Children.SizeBytes);
    }

    [Fact]
    public void Growing_a_partition_into_the_next_one_pushes_it()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);
        var (boot, host) = (disk.Area.Partitions[0], disk.Area.Partitions[1]);
        long hostEnd = host.EndBytes;

        disk.Area.Resize(boot, 3 * GiB);

        Assert.Equal(3 * GiB, boot.SizeBytes);
        Assert.Equal(boot.EndBytes, host.StartBytes);
        Assert.Equal(hostEnd, host.EndBytes);                       // the host keeps its end
        Assert.Equal(host.Children!.SizeBytes, host.Children.Partitions[1].EndBytes);   // and Work shrank to fit

        // No further than the next partition at its smallest.
        disk.Area.Resize(boot, 100 * GiB);
        Assert.Equal(disk.Area.MinimumSizeOf(host), host.SizeBytes);
    }

    [Fact]
    public void Moving_space_to_the_end_closes_the_gaps_without_resizing()
    {
        var disk = DiskLayout.CreateDefault(Mbr, 16 * GiB);
        var host = disk.Area.Partitions[1];
        Assert.False(disk.Area.HasFreeSpaceToMove);   // nothing to do: greyed out

        disk.Area.ResizeFromStart(host, host.SizeBytes - 2 * GiB);   // leaves a gap after the boot partition
        long size = host.SizeBytes;
        Assert.True(disk.Area.HasFreeSpaceToMove);

        disk.Area.RemoveFreeSpace();

        Assert.Equal(disk.Area.Partitions[0].EndBytes, host.StartBytes);
        Assert.Equal(size, host.SizeBytes);
        Assert.False(disk.Area.HasFreeSpaceToMove);
    }

    [Fact]
    public void A_partition_that_may_not_move_is_never_pushed()
    {
        var disk = DiskLayout.CreateDefault(Gpt, 16 * GiB);
        var (system, data) = (disk.Area.Partitions[0], disk.Area.Partitions[1]);
        long dataStart = data.StartBytes;

        disk.Area.Resize(system, 1 * GiB);

        Assert.Equal(200 * MiB, system.SizeBytes);
        Assert.Equal(dataStart, data.StartBytes);
    }

    [Fact]
    public void A_default_disk_saves_in_the_current_imagers_format()
    {
        var file = SettingsFile.CreateNew();
        DiskLayout.Save(DiskLayout.CreateDefault(Mbr, 16 * GiB), file);

        Assert.Equal("WPF_DP_Disk_GPTMBR;MBR;17179869184;1099264;2;3", string.Join(';', file.GptMbrDisk.Rows.Single().Fields));
        Assert.Equal(";;;;;;", string.Join(';', file.AmigaDisks.Rows.Single().Fields));
        Assert.Equal("WPF_DP_Partition_MBR_1;0;Emu68Boot;0;1073741824;MBR;True;FAT32;GPTMBR;WPF_DP_Partition_MBR_1;",
            string.Join(';', file.GptMbrPartitions.Rows[0].Fields));
        Assert.Equal("WPF_DP_Partition_MBR_2_AmigaDisk_Partition_1;0;0;1073479680;Amiga;;True;Amiga;;Workbench;;TRUE;;PFS\\3;;FALSE;;1;;0xffffff;;SDH0;;300;;0x7ffffffe;",
            string.Join(';', file.AmigaPartitions.Rows[0].Fields));
        Assert.StartsWith("WPF_DP_Partition_MBR_2_AmigaDisk_Partition_2;0;1073479680;15030263808;Amiga;;;Amiga;False;Work;",
            string.Join(';', file.AmigaPartitions.Rows[1].Fields));
    }

    [Fact]
    public void No_disk_saves_as_not_available()
    {
        var file = SettingsFile.CreateNew();
        DiskLayout.Save(null, file);

        Assert.All(new[] { file.GptMbrDisk, file.AmigaDisks, file.GptMbrPartitions, file.AmigaPartitions },
            t => Assert.Equal(["NOTAVAILABLE"], t.Rows.Single().Fields));
        Assert.Null(DiskLayout.Load(file, t => DiskSetup.For(t, Sheet)));
    }

    [Fact]
    public void A_saved_disk_loads_and_saves_back_unchanged()
    {
        var disk = DiskLayout.CreateDefault(Gpt, 64 * GiB);
        var host = disk.Area.Partitions[2];
        host.Children!.Resize(host.Children.Partitions[1], 4 * GiB);
        disk.AddAmigaPartition(host, AddPosition.AtEnd, null, 2 * GiB);

        var first = SettingsFile.CreateNew();
        DiskLayout.Save(disk, first);
        var loaded = DiskLayout.Load(first, t => DiskSetup.For(t, Sheet))!;
        var second = SettingsFile.CreateNew();
        DiskLayout.Save(loaded, second);

        Assert.Equal(Text(first), Text(second));
        Assert.Equal(DiskType.Gpt, loaded.Type);
        Assert.Equal(3, loaded.AmigaPartitions.Count());
        Assert.False(loaded.Area.Partitions[0].CanDelete);   // the rules come back too
    }

    [Theory]
    [InlineData("fresh-start.e68")]
    [InlineData("full-setup.e68")]
    public void A_file_from_the_current_imager_goes_through_the_disk_model_byte_for_byte(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Settings", "Fixtures", name);
        var file = SettingsFileFormat.Load(path);

        DiskLayout.Save(DiskLayout.Load(file, t => DiskSetup.For(t, Sheet)), file);

        using var stream = new MemoryStream();
        SettingsFileFormat.Write(file, stream);
        Assert.Equal(File.ReadAllBytes(path), stream.ToArray());
    }

    private static PartitionTypeInfo Fat(DiskLayout disk) => disk.Setup.UserAddable.First(t => t.Code is "FAT32" or "Data");

    private static string Text(SettingsFile file) => string.Join('\n',
        new[] { file.GptMbrDisk, file.AmigaDisks, file.GptMbrPartitions, file.AmigaPartitions }
            .SelectMany(t => t.Rows).Select(r => string.Join(';', r.Fields)));
}
