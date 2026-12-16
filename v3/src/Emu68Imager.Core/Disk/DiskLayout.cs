// A whole disk: its type, its size and its partitions, with the current imager's rules for
// the default layout, adding and deleting partitions, and the partition tables of settings files.
//
// From the current imager: Set-InitialDiskValues, Add-GUIPartitiontoGPTMBRDisk,
// Add-GUIPartitiontoAmigaDisk, Get-DeviceandVolumeNametoUse, Get-GPTMBRFAT32DataVolumeName,
// WPF_DP_Button_AddNew*Partition, Get-SettingsDataforSave and Read-SettingsFile.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.Core.Disk;

public enum DiskType { Mbr, Gpt }

public sealed class DiskLayout
{
    private const string Prefix = "WPF_DP_Partition_";
    private const string NotAvailable = "NOTAVAILABLE";

    private DiskLayout(DiskSetup setup, long diskSizeBytes, long overheadBytes)
    {
        Setup = setup;
        DiskSizeBytes = diskSizeBytes;
        OverheadBytes = overheadBytes;
        Area = new PartitionArea(diskSizeBytes - overheadBytes, DiskRules.Disk);
    }

    public DiskSetup Setup { get; }
    public DiskType Type => Setup.Type;
    public long DiskSizeBytes { get; private set; }

    /// <summary>Space before the first partition and at the end that no partition can use.</summary>
    public long OverheadBytes { get; }

    public PartitionArea Area { get; }

    // Kept for the settings file (NumberofPartitionsGPTMBR, NextPartitionGPTMBRNumber).
    private int _numberOfPartitions;
    private int _nextNumber = 1;

    private string TypeText => Type == DiskType.Gpt ? "GPT" : "MBR";

    /// <summary>The Amiga hosts on the disk, left to right.</summary>
    public IEnumerable<Partition> AmigaHosts => Area.Partitions.Where(p => p.Kind == PartitionKind.AmigaHost);

    /// <summary>Every Amiga partition on the disk, host by host.</summary>
    public IEnumerable<Partition> AmigaPartitions => AmigaHosts.SelectMany(h => h.Children!.Partitions);

    // ---- The default layout ----

    /// <summary>
    /// A new disk as the current imager sets one up. MBR: the Emu68 boot FAT32 partition, then an
    /// ID 76 partition filling the rest. GPT: the Emu68 boot (System) partition, a shared Data
    /// partition, then an Amiga partition filling the rest. The Amiga host gets Workbench, then Work
    /// partitions filling the rest (more than one if Work would be over the file system's limit).
    /// </summary>
    public static DiskLayout CreateDefault(DiskSetup setup, long diskSizeBytes)
    {
        // Disks are counted in whole sectors; the odd bytes at the end are overhead.
        long overhead = setup.OverheadBytes + (diskSizeBytes - DiskSetup.RoundToSector(diskSizeBytes));
        var layout = new DiskLayout(setup, diskSizeBytes, overhead);

        var boot = setup.DefaultOf("Emu68BOOT");
        if (setup.Type == DiskType.Mbr)
        {
            long bootSize = DiskSetup.RoundToSector(DefaultSize(boot, diskSizeBytes));
            long rest = DiskSetup.RoundToSector(diskSizeBytes - overhead - bootSize);
            layout.AddDefault(boot, bootSize, boot.Name);
            layout.AddDefault(setup.DefaultOf("Amiga"), rest, "");
        }
        else
        {
            var data = setup.DefaultOf("Data");
            long systemSize = DiskSetup.RoundToSector(boot.DefaultMaximumAddSizeBytes);
            long dataSize = DiskSetup.RoundToSector(DefaultSize(data, diskSizeBytes));
            long rest = DiskSetup.RoundToSector(diskSizeBytes - overhead - systemSize - dataSize);
            layout.AddDefault(boot, systemSize, boot.Name);
            layout.AddDefault(data, dataSize, data.Name);
            layout.AddDefault(setup.DefaultOf("Amiga"), rest, "");
        }
        return layout;
    }

    // The size divided by the divider, but no more than the default maximum.
    private static long DefaultSize(PartitionTypeInfo type, long diskSizeBytes) =>
        type.SizeDivider > 0 && diskSizeBytes / type.SizeDivider < type.DefaultMaximumAddSizeBytes
            ? diskSizeBytes / type.SizeDivider
            : type.DefaultMaximumAddSizeBytes;

    private void AddDefault(PartitionTypeInfo type, long size, string volumeName)
    {
        if (size <= 0 || Area.UsedExtentBytes + size > Area.SizeBytes) return;
        var partition = NewDiskPartition(type, isDefault: true, Area.UsedExtentBytes, size, NextSaveName());
        partition.VolumeName = volumeName;
        Area.Insert(partition);
        _numberOfPartitions++;
        if (partition.Children is not null) AddDefaultAmigaPartitions(partition);
    }

    private void AddDefaultAmigaPartitions(Partition host)
    {
        var amiga = host.Children!;
        var wb = Setup.Workbench;
        long wbSize = DiskSetup.RoundToCylinder(
            wb.SizeDivider > 0 && host.SizeBytes / wb.SizeDivider < wb.DefaultMaximumAddSizeBytes
                ? host.SizeBytes / wb.SizeDivider : wb.DefaultMaximumAddSizeBytes);
        if (wbSize <= 0 || wbSize > amiga.SizeBytes) return;

        amiga.Insert(NewAmigaPartition(host, isDefault: true, 0, wbSize, new AmigaSettings
        {
            DeviceName = wb.DeviceName, VolumeName = wb.VolumeName, Buffers = wb.Buffers, MaxTransfer = wb.MaxTransfer,
            DosType = wb.DosType, Bootable = wb.Bootable, NoMount = wb.NoMount, Priority = IntText(wb.Priority),
            Mask = wb.Mask, DefaultWorkbenchText = "True", DefaultWorkText = "",
        }));

        // The rest goes to Work: one partition, or several if one would be over the maximum size.
        long remaining = host.SizeBytes - DiskSetup.RdbOverheadBytes - wbSize;
        var work = Setup.Work;
        if (remaining < DiskSetup.CylinderBytes || work.MaximumSizeBytes <= 0) return;
        int count = (int)Math.Ceiling(remaining / (double)work.MaximumSizeBytes);
        long each = DiskSetup.RoundToCylinder(remaining / count);
        long last = DiskSetup.RoundToCylinder(remaining - each * (count - 1));
        string devicePrefix = Regex.Replace(work.DeviceName, @"\d+$", "");
        for (int i = 1; i <= count; i++)
        {
            long size = i == count ? last : each;
            amiga.Insert(NewAmigaPartition(host, isDefault: false, amiga.UsedExtentBytes, size, new AmigaSettings
            {
                DeviceName = count == 1 ? work.DeviceName : $"{devicePrefix}{i}",
                VolumeName = count == 1 ? work.VolumeName : $"{work.VolumeName}_{i}",
                Buffers = work.Buffers, MaxTransfer = work.MaxTransfer, DosType = work.DosType, Bootable = work.Bootable,
                NoMount = work.NoMount, Priority = work.Priority, Mask = work.Mask,
            }));
        }
    }

    // ---- Making partitions, with what may be changed (New-GUIPartition) ----

    private Partition NewDiskPartition(PartitionTypeInfo type, bool isDefault, long start, long size, string saveName)
    {
        bool isHost = type.PartitionType.Equals("Amiga", StringComparison.OrdinalIgnoreCase);
        bool isFat = !isHost;
        // The fixed partitions: the boot partition, and on GPT the shared Data partition.
        bool isFixed = isDefault && isFat;
        return new Partition(isHost ? PartitionKind.AmigaHost : PartitionKind.Fat32, type.Code, saveName, start, size,
            isDefault, isHost ? new PartitionArea(DiskSetup.AmigaSpaceIn(size), DiskRules.Amiga) : null)
        {
            CanDelete = !isFixed,
            CanMove = !isFixed,
            CanResizeStart = !isFixed,
            CanRenameVolume = !isDefault && isFat,
            MinimumBytes = MinimumFor(type),
        };
    }

    // Smallest sizes as the current imager's resize checks: every MBR FAT32 partition uses the
    // Emu68 boot minimum; GPT Data the Data minimum; hosts the Amiga host minimum. (The current
    // imager has no minimum for the GPT System partition; v3 uses the sheet's.)
    private long MinimumFor(PartitionTypeInfo type) => type.Code switch
    {
        "FAT32" => Setup.DefaultOf("Emu68BOOT").MinimumSizeBytes,
        "Data" => Setup.DefaultOf("Data").MinimumSizeBytes,
        "ID76" or "Amiga" => Setup.DefaultOf("Amiga").MinimumSizeBytes,
        _ => type.MinimumSizeBytes,
    };

    private Partition NewAmigaPartition(Partition host, bool isDefault, long start, long size, AmigaSettings settings,
        string? saveName = null)
    {
        var amiga = new AmigaSettings
        {
            DeviceName = settings.DeviceName, VolumeName = settings.VolumeName, DosType = settings.DosType,
            Mask = settings.Mask, MaxTransfer = settings.MaxTransfer, Buffers = settings.Buffers,
            Priority = settings.Priority, Bootable = settings.Bootable, NoMount = settings.NoMount,
            DefaultWorkbenchText = settings.DefaultWorkbenchText, DefaultWorkText = settings.DefaultWorkText,
            // The default Workbench partition keeps the imager's names and flags.
            CanRenameDevice = !isDefault, CanRenameVolume = !isDefault,
            CanChangeBootable = !isDefault, CanChangeMountable = !isDefault,
        };
        foreach (var (k, v) in settings.Kept) amiga.Kept[k] = v;

        saveName ??= $"{host.SaveName}_AmigaDisk_Partition_{host.NextAmigaNumber++}";
        return new Partition(PartitionKind.Amiga, "Amiga", saveName, start, size, isDefault, amiga: amiga)
        {
            CanImportFiles = !isDefault,
            MinimumBytes = Setup.Workbench.MinimumSizeBytes,
            MaximumBytes = Setup.Workbench.MaximumSizeBytes,
        };
    }

    private string NextSaveName() => $"{Prefix}{TypeText}_{_nextNumber++}";

    private static string IntText(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v.ToString(CultureInfo.InvariantCulture) : text;

    // ---- Adding partitions ----

    /// <summary>The partition sizes a new disk partition of this type can have here. Null when it can't be added.</summary>
    public (long Minimum, long Maximum)? SizesForNew(PartitionTypeInfo type, AddPosition position, Partition? selected)
    {
        if (CanAddDiskPartition(type, position, selected) is not null) return null;
        long available = DiskSetup.RoundToSector(Area.GapFor(position, selected)!.Value.SizeBytes);
        return (Area.Rules.AlignUp(type.MinimumSizeBytes), available);
    }

    /// <summary>Why a disk partition can't be added here, in the current imager's words; null if it can.</summary>
    public string? CanAddDiskPartition(PartitionTypeInfo type, AddPosition position, Partition? selected)
    {
        if (position != AddPosition.AtEnd && selected is null) return "You must select a partition!";
        if (Area.Partitions.Count >= Setup.MaximumPartitions)
            return $"You have reached the maximum number of partitions allowed ({Setup.MaximumPartitions}). Cannot create partition!";
        var gap = Area.GapFor(position, selected);
        if (gap is null || DiskSetup.RoundToSector(gap.Value.SizeBytes) < Area.Rules.AlignUp(type.MinimumSizeBytes))
            return "Insufficient freespace to create partition!";
        return null;
    }

    /// <summary>Adds a disk partition of a type the user can add. The size is kept within what fits.</summary>
    public Partition? AddDiskPartition(PartitionTypeInfo type, AddPosition position, Partition? selected, long sizeBytes)
    {
        if (SizesForNew(type, position, selected) is not { } sizes) return null;
        long size = Math.Clamp(DiskSetup.RoundToSector(sizeBytes), sizes.Minimum, sizes.Maximum);
        var gap = Area.GapFor(position, selected)!.Value;
        long start = position == AddPosition.LeftOfSelected ? selected!.StartBytes - size : gap.StartBytes;

        var partition = NewDiskPartition(type, isDefault: false, start, size, NextSaveName());
        if (partition.Kind == PartitionKind.Fat32) partition.VolumeName = NewFatVolumeName(type);
        Area.Insert(partition);
        _numberOfPartitions++;
        return partition;
    }

    // "Shared_1", "Shared_2"...: the first unused name with the type's prefix (Get-GPTMBRFAT32DataVolumeName).
    private string NewFatVolumeName(PartitionTypeInfo type)
    {
        var used = Area.Partitions.Where(p => p.Code == type.Code).Select(p => p.VolumeName).ToHashSet();
        for (int i = 1; ; i++)
            if (!used.Contains($"{type.Name}{i}")) return $"{type.Name}{i}";
    }

    /// <summary>The sizes a new Amiga partition can have here. Null when it can't be added.</summary>
    public (long Minimum, long Maximum)? SizesForNew(Partition host, AddPosition position, Partition? selected)
    {
        if (CanAddAmigaPartition(host, position, selected) is not null) return null;
        return (DiskSetup.RoundToCylinder(Setup.Workbench.MinimumSizeBytes), AmigaSpaceFor(host, position, selected));
    }

    private long AmigaSpaceFor(Partition host, AddPosition position, Partition? selected)
    {
        var gap = host.Children!.GapFor(position, selected);
        return DiskSetup.RoundToCylinder(Math.Min(gap?.SizeBytes ?? 0, Setup.Workbench.MaximumSizeBytes));
    }

    /// <summary>Why an Amiga partition can't be added here, in the current imager's words; null if it can.</summary>
    public string? CanAddAmigaPartition(Partition host, AddPosition position, Partition? selected)
    {
        if (position != AddPosition.AtEnd && selected is null) return "You must select a partition!";
        int most = Setup.Work.MaximumNumberPartitions;
        if (most > 0 && host.Children!.Partitions.Count >= most)
            return $"You have {most} partitions on this disk! No more partitions can be added.";
        if (AmigaSpaceFor(host, position, selected) < DiskSetup.RoundToCylinder(Setup.Workbench.MinimumSizeBytes))
            return "Insufficient freespace to create partition!";
        return null;
    }

    /// <summary>Adds an Amiga partition with the Work defaults and the next free device and volume names.</summary>
    public Partition? AddAmigaPartition(Partition host, AddPosition position, Partition? selected, long sizeBytes)
    {
        if (SizesForNew(host, position, selected) is not { } sizes) return null;
        long size = Math.Clamp(DiskSetup.RoundToCylinder(sizeBytes), sizes.Minimum, sizes.Maximum);
        var gap = host.Children!.GapFor(position, selected)!.Value;
        long start = position == AddPosition.LeftOfSelected ? selected!.StartBytes - size : gap.StartBytes;

        var work = Setup.Work;
        var (device, volume) = NewAmigaNames();
        var partition = NewAmigaPartition(host, isDefault: false, start, size, new AmigaSettings
        {
            DeviceName = device, VolumeName = volume, Buffers = work.Buffers, DosType = work.DosType,
            NoMount = work.NoMount, Bootable = work.Bootable, Priority = IntText(work.Priority),
            MaxTransfer = work.MaxTransfer, Mask = work.Mask,
        });
        host.Children.Insert(partition);
        return partition;
    }

    // The current imager's Get-DeviceandVolumeNametoUse, across every Amiga partition on the disk.
    // Device: the Work device prefix (SDH) and the first number not used, counting the names in
    // sorted order. Volume: "Work" if free, otherwise the first free "Work_n".
    private (string Device, string Volume) NewAmigaNames()
    {
        var all = AmigaPartitions.Select(p => p.Amiga!).ToList();
        string prefix = Regex.Replace(Setup.Work.DeviceName, @"\d", "");
        string? device = null;
        int number = 0;
        foreach (var name in all.Select(a => a.DeviceName).Order(StringComparer.OrdinalIgnoreCase))
        {
            if (name.Replace(prefix, "", StringComparison.OrdinalIgnoreCase) != number.ToString(CultureInfo.InvariantCulture))
            {
                device = $"{prefix}{number}";
                break;
            }
            number++;
        }
        device ??= $"{prefix}{number}";

        string work = Setup.Work.VolumeName, system = Setup.Workbench.VolumeName, workPrefix = $"{work}_";
        if (!all.Any(a => a.VolumeName.Equals(work, StringComparison.OrdinalIgnoreCase)))
            return (device, work);
        int counter = 1;
        foreach (var name in all.Select(a => a.VolumeName)
                     .Where(v => !v.Equals(system, StringComparison.OrdinalIgnoreCase) && !v.Equals(work, StringComparison.OrdinalIgnoreCase)
                                 && v.Contains(workPrefix, StringComparison.OrdinalIgnoreCase))
                     .Order(StringComparer.OrdinalIgnoreCase))
        {
            if (!int.TryParse(name.Replace(workPrefix, "", StringComparison.OrdinalIgnoreCase), out var n) || n != counter)
                return (device, $"{workPrefix}{counter}");
            counter++;
        }
        return (device, $"{workPrefix}{counter}");
    }

    // ---- Deleting ----

    /// <summary>
    /// True when deleting this partition means no Workbench is installed: the default Amiga host,
    /// or the default Workbench partition. The current imager asks first, then turns off the OS install.
    /// </summary>
    public static bool DeletingRemovesWorkbench(Partition partition) =>
        partition.IsDefault && partition.Kind is PartitionKind.AmigaHost or PartitionKind.Amiga;

    /// <summary>Deletes a disk partition (an Amiga host takes its Amiga partitions with it).</summary>
    public bool Delete(Partition partition)
    {
        if (!Area.Partitions.Contains(partition)) return false;
        if (!Area.Remove(partition)) return false;
        _numberOfPartitions--;
        return true;
    }

    /// <summary>The Amiga host holding an Amiga partition.</summary>
    public Partition? HostOf(Partition amigaPartition) =>
        AmigaHosts.FirstOrDefault(h => h.Children!.Partitions.Contains(amigaPartition));

    // ---- Changing the disk ----

    /// <summary>
    /// Uses a disk of another size with the same partitions, when they still fit. Returns false
    /// (and changes nothing) when they don't.
    /// </summary>
    public bool TryChangeDiskSize(long diskSizeBytes, out DiskLayout? changed)
    {
        changed = null;
        long overhead = Setup.OverheadBytes + (diskSizeBytes - DiskSetup.RoundToSector(diskSizeBytes));
        if (diskSizeBytes - overhead < Area.UsedExtentBytes) return false;

        var layout = new DiskLayout(Setup, diskSizeBytes, overhead)
        { _numberOfPartitions = _numberOfPartitions, _nextNumber = _nextNumber };
        foreach (var p in Area.Partitions) layout.Area.InsertAsLoaded(p);
        changed = layout;
        return true;
    }

    // ---- Settings files ----

    /// <summary>Reads the partitions of a settings file. Null when the file has no disk set up.</summary>
    public static DiskLayout? Load(SettingsFile file, Func<DiskType, DiskSetup> setupFor)
    {
        var disk = file.GptMbrDisk.Rows.FirstOrDefault();
        if (disk is null || disk.Fields.FirstOrDefault() == NotAvailable) return null;

        var type = DiskSetup.Parse(disk["DiskType"] ?? "");
        if (!TryLong(disk["DiskSizeBytes"], out var size) || !TryLong(disk["GPTMBROverheadBytes"], out var overhead))
            return null;

        var setup = setupFor(type);
        var layout = new DiskLayout(setup, size, overhead)
        {
            _numberOfPartitions = (int)(TryLong(disk["NumberofPartitionsGPTMBR"], out var n) ? n : 0),
            _nextNumber = (int)(TryLong(disk["NextPartitionGPTMBRNumber"], out var next) ? next : 1),
        };

        foreach (var row in file.GptMbrPartitions.Rows.Where(r => r.Fields.FirstOrDefault() != NotAvailable))
        {
            string code = row["PartitionSubType"] ?? "";
            bool isDefault = IsTrue(row["DefaultGPTMBRPartition"]);
            if (setup.TypeForCode(code, isDefault) is not { } partitionType) continue;
            TryLong(row["StartingPositionBytes"], out var start);
            TryLong(row["PartitionSizeBytes"], out var partitionSize);
            var saveName = row["Name"] is { Length: > 0 } name ? name : row["PartitionName"] ?? "";
            var partition = layout.NewDiskPartition(partitionType, isDefault, start, partitionSize, saveName);
            partition.VolumeName = row["VolumeName"] ?? "";
            partition.PartitionNameText = row["PartitionName"] ?? "";
            partition.ImportedFilesPath = row["ImportedFilesPath"] ?? "";
            partition.ImportedFilesSpaceBytes = TryLong(row["ImportedFilesSpaceBytes"], out var imported) ? imported : 0;
            layout.Area.InsertAsLoaded(partition);
        }

        foreach (var row in file.AmigaPartitions.Rows.Where(r => r.Fields.FirstOrDefault() != NotAvailable))
        {
            string name = row["Name"] ?? "";
            int at = name.IndexOf("_AmigaDisk_", StringComparison.Ordinal);
            var host = at < 0 ? null : layout.AmigaHosts.FirstOrDefault(h => h.SaveName == name[..at]);
            if (host is null) continue;

            var settings = new AmigaSettings
            {
                DeviceName = row["DeviceName"] ?? "", VolumeName = row["VolumeName"] ?? "", DosType = row["DosType"] ?? "",
                Mask = row["Mask"] ?? "", MaxTransfer = row["MaxTransfer"] ?? "", Buffers = row["Buffers"] ?? "",
                Priority = row["Priority"] ?? "", Bootable = row["Bootable"] ?? "", NoMount = row["NoMount"] ?? "",
                DefaultWorkbenchText = row["DefaultAmigaWorkbenchPartition"] ?? "",
                DefaultWorkText = row["DefaultAmigaWorkPartition"] ?? "",
            };
            foreach (var column in KeptAmigaColumns)
                settings.Kept[column] = row[column] ?? "";

            TryLong(row["StartingPositionBytes"], out var start);
            TryLong(row["PartitionSizeBytes"], out var partitionSize);
            var partition = layout.NewAmigaPartition(host, IsTrue(settings.DefaultWorkbenchText), start, partitionSize,
                settings, name);
            partition.ImportedFilesPath = row["ImportedFilesPath"] ?? "";
            partition.ImportedFilesSpaceBytes = TryLong(row["ImportedFilesSpaceBytes"], out var imported) ? imported : 0;
            host.Children!.InsertAsLoaded(partition);

            // New Amiga partitions get numbers after the loaded ones, so names never repeat.
            if (int.TryParse(name[(name.LastIndexOf('_') + 1)..], out var number))
                host.NextAmigaNumber = Math.Max(host.NextAmigaNumber, number + 1);
        }
        return layout;
    }

    private static readonly string[] KeptAmigaColumns =
    [
        "VolumeNameOriginalImportedValue", "BootableOriginalImportedValue", "DosTypeOriginalImportedValue",
        "NoMountOriginalImportedValue", "PriorityOriginalImportedValue", "MaxTransferOriginalImportedValue",
        "DeviceNameOriginalImportedValue", "BuffersOriginalImportedValue", "MaskOriginalValue",
    ];

    /// <summary>Writes the disk and partition tables as the current imager does. A null layout writes "no disk".</summary>
    public static void Save(DiskLayout? layout, SettingsFile file)
    {
        SettingsTable[] tables = [file.GptMbrDisk, file.AmigaDisks, file.GptMbrPartitions, file.AmigaPartitions];
        foreach (var table in tables) table.Rows.Clear();

        if (layout is not null)
        {
            Row(file.GptMbrDisk, "WPF_DP_Disk_GPTMBR", layout.TypeText, Num(layout.DiskSizeBytes), Num(layout.OverheadBytes),
                Num(layout._numberOfPartitions), Num(layout._nextNumber));

            // The current imager writes one empty row per Amiga disk (it reads the wrong properties).
            foreach (var _ in layout.AmigaHosts)
                Row(file.AmigaDisks, "", "", "", "", "", "", "");

            foreach (var p in layout.Area.Partitions)
                Row(file.GptMbrPartitions, p.PartitionNameText ?? p.SaveName, Num(p.ImportedFilesSpaceBytes), p.VolumeName,
                    Num(p.StartBytes), Num(p.SizeBytes), layout.TypeText, p.IsDefault ? "True" : "False", p.Code, "GPTMBR",
                    p.SaveName, p.ImportedFilesPath);

            foreach (var p in layout.AmigaPartitions)
            {
                var a = p.Amiga!;
                string Kept(string column) => a.Kept.GetValueOrDefault(column, "");
                Row(file.AmigaPartitions, p.SaveName, Num(p.ImportedFilesSpaceBytes), Num(p.StartBytes), Num(p.SizeBytes),
                    "Amiga", p.ImportedFilesPath, a.DefaultWorkbenchText, "Amiga", a.DefaultWorkText,
                    a.VolumeName, Kept("VolumeNameOriginalImportedValue"), a.Bootable, Kept("BootableOriginalImportedValue"),
                    a.DosType, Kept("DosTypeOriginalImportedValue"), a.NoMount, Kept("NoMountOriginalImportedValue"),
                    a.Priority, Kept("PriorityOriginalImportedValue"), a.MaxTransfer, Kept("MaxTransferOriginalImportedValue"),
                    a.DeviceName, Kept("DeviceNameOriginalImportedValue"), a.Buffers, Kept("BuffersOriginalImportedValue"),
                    a.Mask, Kept("MaskOriginalValue"));
            }
        }

        foreach (var table in tables)
            if (table.Rows.Count == 0) Row(table, NotAvailable);
    }

    private static void Row(SettingsTable table, params string[] fields) => table.AddRow().Fields.AddRange(fields);

    private static string Num(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool IsTrue(string? text) => string.Equals(text, "True", StringComparison.OrdinalIgnoreCase);

    private static bool TryLong(string? text, out long value)
    {
        // Sizes are written as [decimal] by the current imager, so allow a fraction.
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var d))
        {
            value = (long)d;
            return true;
        }
        value = 0;
        return false;
    }
}
