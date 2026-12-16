// A whole disk: its type and its partitions. New disks start with the default layout:
// an Emu68 boot FAT32 partition, then an Amiga host holding Workbench and Work.
using System;

namespace Emu68Imager.Core.Disk;

public enum DiskType { Mbr, Gpt }

public sealed class DiskLayout
{
    private DiskLayout(DiskType type, PartitionArea area)
    {
        Type = type;
        Area = area;
    }

    public DiskType Type { get; }
    public PartitionArea Area { get; }

    public static DiskLayout CreateDefault(DiskType type, long diskSizeBytes, DiskRules? rules = null)
    {
        rules ??= DiskRules.Placeholder;
        var area = new PartitionArea(diskSizeBytes, rules);

        long bootSize = Math.Min(rules.Emu68BootDefaultBytes, area.SizeBytes / 4);
        area.Add(PartitionKind.Fat32, "EMU68BOOT", 0, bootSize, isDefault: true);

        long hostSize = Math.Min(rules.AmigaHostDefaultMaximumBytes, area.SizeBytes - bootSize);
        var host = area.Add(PartitionKind.AmigaHost, "Amiga",
            bootSize, hostSize, isDefault: true);

        if (host?.Children is { } amiga)
        {
            long workbenchSize = Math.Min(rules.WorkbenchDefaultBytes, amiga.SizeBytes / 2);
            amiga.Add(PartitionKind.Amiga, "Workbench", 0, workbenchSize, isDefault: true,
                amiga: new AmigaSettings { DeviceName = "DH0", VolumeName = "Workbench", Bootable = true, Priority = 0 });
            amiga.Add(PartitionKind.Amiga, "Work", workbenchSize, amiga.SizeBytes - workbenchSize, isDefault: true,
                amiga: new AmigaSettings { DeviceName = "DH1", VolumeName = "Work", Priority = -1 });
        }

        return new DiskLayout(type, area);
    }
}
