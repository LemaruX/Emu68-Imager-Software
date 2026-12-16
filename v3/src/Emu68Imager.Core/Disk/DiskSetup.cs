// The disk set-up values from the input data sheet (tables DiskTypes, PartitionTypes and
// DiskDefaults), and the fixed sizes the current imager uses (Assets/Variables/SetVariables.ps1).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Disk;

/// <summary>One row of PartitionTypes: a kind of partition on an MBR or GPT disk.</summary>
/// <param name="PartitionType">"Emu68BOOT", "Amiga" or "Data".</param>
/// <param name="Code">How the current imager names it in settings files: FAT32, ID76 (MBR), System, Data, Amiga (GPT).</param>
/// <param name="TableCode">The partition table's type for it (sheet PartitionCode): 0xB or 0x76 on MBR, a GUID on GPT.</param>
public sealed record PartitionTypeInfo(
    DiskType DiskType, bool IsDefault, string PartitionType, string Code, bool UserCanAdd, bool DefaultUserAdd,
    string Label, string Name, long DefaultMaximumAddSizeBytes, long MinimumSizeBytes, long SizeDivider,
    string TableCode = "");

/// <summary>One Amiga row of DiskDefaults: the Workbench ("System") or Work partition.</summary>
public sealed record AmigaPartitionDefaults(
    string DeviceName, string VolumeName, string Buffers, string MaxTransfer, string Mask, string DosType,
    string Bootable, string NoMount, string Priority, long MinimumSizeBytes, long MaximumSizeBytes,
    long SizeDivider, long DefaultMaximumAddSizeBytes, int MaximumNumberPartitions);

public sealed class DiskSetup
{
    // Fixed in the current imager.
    public const long SectorBytes = 512;
    public const long CylinderBytes = 16 * 63 * 512;           // heads * sectors * block size
    public const long RdbOverheadBytes = 2 * CylinderBytes;    // the Amiga disk header (RDB) takes two cylinders

    public required DiskType Type { get; init; }
    public required string FriendlyName { get; init; }

    /// <summary>Space before the first partition plus the room the disk writer needs (GapAtStartBytes + HSTImagerOverheadBytes).</summary>
    public required long OverheadBytes { get; init; }

    public required int MaximumPartitions { get; init; }

    /// <summary>The sector the partition area starts at (sheet FirstPartitionStartSector); partition starts are counted from it.</summary>
    public required long FirstPartitionStartSector { get; init; }
    public required IReadOnlyList<PartitionTypeInfo> PartitionTypes { get; init; }
    public required AmigaPartitionDefaults Workbench { get; init; }
    public required AmigaPartitionDefaults Work { get; init; }

    /// <summary>The kinds of partition the user can add to this disk type, in sheet order.</summary>
    public IEnumerable<PartitionTypeInfo> UserAddable => PartitionTypes.Where(t => t.UserCanAdd);

    /// <summary>The partition type row for a settings-file code (FAT32, ID76, System, Data, Amiga).</summary>
    public PartitionTypeInfo? TypeForCode(string code, bool isDefault) =>
        PartitionTypes.FirstOrDefault(t => t.IsDefault == isDefault && t.Code == code)
        ?? PartitionTypes.FirstOrDefault(t => t.Code == code);

    public PartitionTypeInfo DefaultOf(string partitionType) =>
        PartitionTypes.First(t => t.IsDefault && t.PartitionType.Equals(partitionType, StringComparison.OrdinalIgnoreCase));

    /// <summary>The disk types in the sheet, in sheet order, and which one starts selected.</summary>
    public static IReadOnlyList<(DiskType Type, string FriendlyName, bool IsDefault)> DiskTypes(InputDataSheet sheet) =>
        sheet["DiskTypes"].Select(r => (Parse(r["DiskType"]), r["DiskTypeFriendlyName"], r.GetBool("Default"))).ToList();

    public static DiskSetup For(DiskType type, InputDataSheet sheet)
    {
        var name = type == DiskType.Gpt ? "GPT" : "MBR";
        var disk = sheet["DiskTypes"].First(r => r["DiskType"] == name);
        var amiga = sheet["DiskDefaults"].Where(r => r["Type"] == "Amiga").ToList();

        return new DiskSetup
        {
            Type = type,
            FriendlyName = disk["DiskTypeFriendlyName"],
            OverheadBytes = Long(disk["GapAtStartBytes"]) + Long(disk["HSTImagerOverheadBytes"]),
            MaximumPartitions = (int)Long(disk["MaximumNumberPartitions"]),
            FirstPartitionStartSector = Long(disk["FirstPartitionStartSector"]),
            PartitionTypes = sheet["PartitionTypes"].Where(r => r["DiskType"] == name).Select(r => new PartitionTypeInfo(
                type, r.GetBool("DefaultPartition"), r["PartitionType"], CodeOf(type, r), r.GetBool("UserCanAdd"),
                r.GetBool("DefaultUserAddPartition"), r["PartitionLabelGUI"], r["PartitionName"],
                Long(r["DefaultMaximumAddSizeBytes"]), Long(r["MinimumSizeBytes"]), Long(r["SizeDivider"]),
                r["PartitionCode"])).ToList(),
            Workbench = Amiga(amiga.First(r => r["Disk"] == "System")),
            Work = Amiga(amiga.First(r => r["Disk"] == "Work")),
        };
    }

    // The default partitions have no PartitionCodeEmu68Imager in the sheet; the current imager's
    // code names them FAT32/ID76 on MBR and System/Data/Amiga on GPT.
    private static string CodeOf(DiskType type, InputDataRow row)
    {
        var code = row["PartitionCodeEmu68Imager"];
        if (code.Length > 0) return code;
        return (type, row["PartitionType"].ToUpperInvariant()) switch
        {
            (DiskType.Mbr, "EMU68BOOT") => "FAT32",
            (DiskType.Mbr, "AMIGA") => "ID76",
            (DiskType.Gpt, "EMU68BOOT") => "System",
            (DiskType.Gpt, "AMIGA") => "Amiga",
            _ => "Data",
        };
    }

    private static AmigaPartitionDefaults Amiga(InputDataRow r) => new(
        r["DeviceName"], r["VolumeName"], r["Buffers"], r["MaxTransfer"], r["Mask"], r["DosType"], r["BootableFlag"],
        r["NoMountFlag"], r["Priority"], Long(r["MinimumSizeBytes"]), Long(r["MaximumSizeBytes"]),
        Long(r["SizeDivider"]), Long(r["DefaultMaximumAddSizeBytes"]), (int)Long(r["MaximumNumberPartitions"]));

    internal static DiskType Parse(string text) =>
        string.Equals(text, "GPT", StringComparison.OrdinalIgnoreCase) ? DiskType.Gpt : DiskType.Mbr;

    private static long Long(string text) =>
        long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0;

    public static long RoundToSector(long bytes) => bytes / SectorBytes * SectorBytes;
    public static long RoundToCylinder(long bytes) => bytes / CylinderBytes * CylinderBytes;

    /// <summary>The space for Amiga partitions inside an Amiga host of this size: whole cylinders after the RDB.</summary>
    public static long AmigaSpaceIn(long hostSizeBytes) => Math.Max(0, RoundToCylinder(hostSizeBytes - RdbOverheadBytes));
}
