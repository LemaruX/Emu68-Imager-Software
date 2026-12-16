using Emu68Imager.Core.Disk;
using static Emu68Imager.Core.Disk.ByteSize;

namespace Emu68Imager.Core.Tests.Disk;

public class PartitionAreaTests
{
    private static readonly DiskRules Rules = DiskRules.Placeholder;

    [Fact]
    public void Default_layout_has_boot_then_amiga_host_with_workbench_and_work()
    {
        var disk = DiskLayout.CreateDefault(DiskType.Mbr, 16 * GiB);

        Assert.Collection(disk.Area.Partitions,
            p => { Assert.Equal(PartitionKind.Fat32, p.Kind); Assert.Equal(0, p.StartBytes); Assert.Equal(1 * GiB, p.SizeBytes); },
            p => { Assert.Equal(PartitionKind.AmigaHost, p.Kind); Assert.Equal(1 * GiB, p.StartBytes); Assert.Equal(8 * GiB, p.SizeBytes); });

        var amiga = disk.Area.Partitions[1].Children!;
        Assert.Equal(8 * GiB - Rules.RdbOverheadBytes, amiga.SizeBytes);
        Assert.Equal(["Workbench", "Work"], amiga.Partitions.Select(p => p.Name));
        Assert.Equal(amiga.SizeBytes, amiga.UsedExtentBytes);   // Work fills the rest
        Assert.True(amiga.Partitions[0].Amiga!.Bootable);
    }

    [Fact]
    public void Resize_stops_at_the_next_partition_and_at_the_minimum()
    {
        var area = new PartitionArea(10 * GiB, Rules);
        var first = area.Add(PartitionKind.Fat32, "A", 0, 1 * GiB)!;
        area.Add(PartitionKind.Fat32, "B", 3 * GiB, 1 * GiB);
        var second = area.Partitions[1];
        area.Move(second, 3 * GiB);

        Assert.Equal(3 * GiB, area.Resize(first, 5 * GiB));             // up to B
        Assert.Equal(Rules.Fat32MinimumBytes, area.Resize(first, 1));    // not below the minimum
    }

    [Fact]
    public void Sizes_are_rounded_down_to_the_alignment()
    {
        var area = new PartitionArea(10 * GiB, Rules);
        var p = area.Add(PartitionKind.Fat32, "A", 0, 1 * GiB)!;

        Assert.Equal(500 * MiB, area.Resize(p, 500 * MiB + 12345));
    }

    [Fact]
    public void Add_goes_into_the_free_gap_and_never_overlaps()
    {
        var area = new PartitionArea(4 * GiB, Rules);
        area.Add(PartitionKind.Fat32, "A", 0, 1 * GiB);

        Assert.Null(area.Add(PartitionKind.Fat32, "inside A", 512 * MiB));   // not free there
        var b = area.Add(PartitionKind.AmigaHost, "B", 2 * GiB)!;           // default 4 GiB, but only 3 GiB free
        Assert.Equal(1 * GiB, b.StartBytes);                                 // starts at the start of the gap
        Assert.Equal(3 * GiB, b.SizeBytes);
        Assert.Equal(0, area.FreeBytes);
    }

    [Fact]
    public void Default_partitions_cannot_be_removed()
    {
        var disk = DiskLayout.CreateDefault(DiskType.Gpt, 16 * GiB);

        Assert.False(disk.Area.Remove(disk.Area.Partitions[0]));
        Assert.Equal(2, disk.Area.Partitions.Count);
    }

    [Fact]
    public void Remove_free_space_packs_partitions_to_the_left()
    {
        var area = new PartitionArea(10 * GiB, Rules);
        var a = area.Add(PartitionKind.Fat32, "A", 0, 1 * GiB)!;
        var b = area.Add(PartitionKind.Fat32, "B", 5 * GiB, 1 * GiB)!;
        area.Move(b, 6 * GiB);
        area.Remove(a);

        area.RemoveFreeSpace();

        Assert.Equal(0, b.StartBytes);
        Assert.Single(area.Segments(), s => s.IsFree);
    }

    [Fact]
    public void Move_stays_inside_the_free_space_either_side()
    {
        var area = new PartitionArea(10 * GiB, Rules);
        area.Add(PartitionKind.Fat32, "A", 0, 1 * GiB);
        var b = area.Add(PartitionKind.Fat32, "B", 5 * GiB, 1 * GiB)!;   // lands at 1 GiB, the start of the gap

        Assert.Equal(1 * GiB, area.Move(b, 0));                // cannot pass A
        Assert.Equal(9 * GiB, area.Move(b, 20 * GiB));         // cannot pass the end
    }

    [Fact]
    public void Amiga_host_cannot_shrink_below_its_amiga_partitions()
    {
        var disk = DiskLayout.CreateDefault(DiskType.Mbr, 16 * GiB);
        var host = disk.Area.Partitions[1];
        var amiga = host.Children!;
        amiga.Resize(amiga.Partitions[1], 1 * GiB);                // Work: 1 GiB, so 2 GiB used

        long size = disk.Area.Resize(host, 1 * GiB);

        Assert.Equal(2 * GiB + Rules.RdbOverheadBytes, size);
        Assert.Equal(2 * GiB, amiga.SizeBytes);
    }

    [Fact]
    public void Growing_the_amiga_host_gives_free_space_inside_it()
    {
        var disk = DiskLayout.CreateDefault(DiskType.Mbr, 16 * GiB);
        var host = disk.Area.Partitions[1];

        disk.Area.Resize(host, 10 * GiB);

        Assert.Equal(10 * GiB - Rules.RdbOverheadBytes, host.Children!.SizeBytes);
        Assert.Equal(2 * GiB, host.Children.FreeBytes);
    }

    [Fact]
    public void Changed_is_raised_once_per_change()
    {
        var area = new PartitionArea(10 * GiB, Rules);
        var p = area.Add(PartitionKind.Fat32, "A", 0, 1 * GiB)!;
        int count = 0;
        area.Changed += () => count++;

        area.Resize(p, 2 * GiB);
        area.Resize(p, 2 * GiB);   // no change, no event

        Assert.Equal(1, count);
    }
}
