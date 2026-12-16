// One partition. On the disk it is FAT32 or an Amiga host (ID 76); inside an Amiga host
// it is an Amiga partition with its own settings.
namespace Emu68Imager.Core.Disk;

public enum PartitionKind
{
    Fat32,      // FAT32 partition on the disk; the default one holds the Emu68 boot files
    AmigaHost,  // ID 76 (MBR) or Amiga host (GPT) partition: holds Amiga partitions
    Amiga,      // Amiga partition inside an Amiga host, e.g. Workbench or Work
}

public sealed class Partition
{
    internal Partition(PartitionKind kind, string name, long startBytes, long sizeBytes, bool isDefault,
        PartitionArea? children = null, AmigaSettings? amiga = null)
    {
        Kind = kind;
        Name = name;
        StartBytes = startBytes;
        SizeBytes = sizeBytes;
        IsDefault = isDefault;
        Children = children;
        Amiga = amiga;
    }

    public PartitionKind Kind { get; }
    public string Name { get; set; }
    public long StartBytes { get; internal set; }
    public long SizeBytes { get; internal set; }
    public long EndBytes => StartBytes + SizeBytes;

    // Made by the imager when the disk was set up. It can be resized but not deleted.
    public bool IsDefault { get; }

    // For an Amiga host: the Amiga partitions inside it.
    public PartitionArea? Children { get; }

    // For an Amiga partition: device name, DosType and so on.
    public AmigaSettings? Amiga { get; }

    public override string ToString() => $"{Name} ({Kind}) {ByteSize.Format(SizeBytes)} at {ByteSize.Format(StartBytes)}";
}

// Settings of one Amiga partition. Settings file: RDB partition details.
public sealed class AmigaSettings
{
    public string DeviceName { get; set; } = "DH0";
    public string VolumeName { get; set; } = "Workbench";
    public string DosType { get; set; } = "PFS\\3";
    public string Mask { get; set; } = "0x7FFFFFFC";
    public string MaxTransfer { get; set; } = "0x1FE00";
    public int Buffers { get; set; } = 300;
    public int Priority { get; set; }
    public bool Bootable { get; set; }
    public bool Mountable { get; set; } = true;

    // Folder whose files are copied into this partition when the disk is written.
    public string? ImportFolder { get; set; }
}
