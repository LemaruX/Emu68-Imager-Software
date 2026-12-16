// One partition. On the disk it is a FAT32 partition or an Amiga host (ID 76 on MBR, Amiga on
// GPT); inside an Amiga host it is an Amiga partition with its own settings.
//
// What the user may change follows the current imager (Assets/Functions/SetupDisk/New-GUIPartition.ps1).
namespace Emu68Imager.Core.Disk;

public enum PartitionKind
{
    Fat32,      // FAT32 on the disk: the Emu68 boot partition, or a shared data partition
    AmigaHost,  // ID 76 (MBR) or Amiga (GPT) partition: holds Amiga partitions
    Amiga,      // Amiga partition inside an Amiga host, e.g. Workbench or Work
}

public sealed class Partition
{
    internal Partition(PartitionKind kind, string code, string saveName, long startBytes, long sizeBytes,
        bool isDefault, PartitionArea? children = null, AmigaSettings? amiga = null)
    {
        Kind = kind;
        Code = code;
        SaveName = saveName;
        StartBytes = startBytes;
        SizeBytes = sizeBytes;
        IsDefault = isDefault;
        Children = children;
        Amiga = amiga;
    }

    public PartitionKind Kind { get; }

    /// <summary>The settings-file partition type: FAT32 or ID76 (MBR); System, Data or Amiga (GPT); Amiga inside a host.</summary>
    public string Code { get; }

    /// <summary>The name the settings file knows it by, e.g. WPF_DP_Partition_MBR_2 or WPF_DP_Partition_MBR_2_AmigaDisk_Partition_1.</summary>
    public string SaveName { get; }

    public long StartBytes { get; internal set; }
    public long SizeBytes { get; internal set; }
    public long EndBytes => StartBytes + SizeBytes;

    /// <summary>Made by the imager when the disk was set up (DefaultGPTMBRPartition, DefaultAmigaWorkbenchPartition).</summary>
    public bool IsDefault { get; }

    /// <summary>FAT32 volume name. Empty for Amiga hosts. Amiga partitions use <see cref="AmigaSettings.VolumeName"/>.</summary>
    public string VolumeName { get; set; } = "";

    /// <summary>What the bar and table show.</summary>
    public string Name => Amiga?.VolumeName ?? (Kind == PartitionKind.AmigaHost
        ? (Code == "ID76" ? "ID 76" : "Amiga") : VolumeName);

    // What may be changed. Set when the partition is made.
    public bool CanDelete { get; internal init; } = true;
    public bool CanMove { get; internal init; } = true;
    public bool CanResizeStart { get; internal init; } = true;
    public bool CanRenameVolume { get; internal init; }
    public bool CanImportFiles { get; internal init; }

    /// <summary>Smallest size for this kind of partition (an Amiga host also needs room for what is inside).</summary>
    public long MinimumBytes { get; internal init; }

    /// <summary>Largest size (Amiga partitions only; the limit of the file system).</summary>
    public long MaximumBytes { get; internal init; } = long.MaxValue;

    /// <summary>For an Amiga host: the Amiga partitions inside it.</summary>
    public PartitionArea? Children { get; }

    /// <summary>For an Amiga partition: device name, DosType and so on.</summary>
    public AmigaSettings? Amiga { get; }

    /// <summary>Folder whose files are copied into the partition when the disk is written.</summary>
    public string ImportedFilesPath { get; set; } = "";
    public long ImportedFilesSpaceBytes { get; set; }

    /// <summary>For an Amiga host: the next number for an Amiga partition's save name.</summary>
    internal int NextAmigaNumber { get; set; } = 1;

    /// <summary>The PartitionName field as read, written back unchanged (null: write the save name).</summary>
    internal string? PartitionNameText { get; set; }

    public override string ToString() => $"{Name} ({Code}) {ByteSize.Format(SizeBytes)} at {ByteSize.Format(StartBytes)}";
}

/// <summary>
/// Settings of one Amiga partition (settings file: RDB partition details). Kept as the text the
/// settings file holds, so a loaded file saves back unchanged.
/// </summary>
public sealed class AmigaSettings
{
    public string DeviceName { get; set; } = "";
    public string VolumeName { get; set; } = "";
    public string DosType { get; set; } = "";
    public string Mask { get; set; } = "";
    public string MaxTransfer { get; set; } = "";
    public string Buffers { get; set; } = "";
    public string Priority { get; set; } = "";

    /// <summary>"TRUE" or "FALSE" from the sheet, "True" or "False" once changed, as the current imager writes them.</summary>
    public string Bootable { get; set; } = "";
    public string NoMount { get; set; } = "";

    public bool IsBootable
    {
        get => string.Equals(Bootable, "True", System.StringComparison.OrdinalIgnoreCase);
        set { if (value != IsBootable) Bootable = value ? "True" : "False"; }
    }

    public bool IsMountable
    {
        get => !string.Equals(NoMount, "True", System.StringComparison.OrdinalIgnoreCase);
        set { if (value != IsMountable) NoMount = value ? "False" : "True"; }
    }

    // The default Workbench partition keeps the imager's names, boot flag and mount flag.
    public bool CanRenameDevice { get; internal init; } = true;
    public bool CanRenameVolume { get; internal init; } = true;
    public bool CanChangeBootable { get; internal init; } = true;
    public bool CanChangeMountable { get; internal init; } = true;

    /// <summary>Columns of the settings file v3 doesn't use (…OriginalImportedValue), written back as read.</summary>
    internal System.Collections.Generic.Dictionary<string, string> Kept { get; } = [];

    /// <summary>The DefaultAmigaWorkbenchPartition and DefaultAmigaWorkPartition fields, as the current imager writes them.</summary>
    internal string DefaultWorkbenchText { get; set; } = "";
    internal string DefaultWorkText { get; set; } = "False";
}
