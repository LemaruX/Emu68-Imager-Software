// Makes the package folders and writes the icons for drives and new drawers, as the current
// imager's Write-FoldersandIcons does. Each icon is a default icon kept by OsInstaller, chosen by the
// DiskIcons table (the row whose DiskType and IconType lists hold the task's), in this order:
//   1. an "ImportedFiles" drawer icon on each Amiga partition with imported files;
//   2. a disk icon (IconType "Data") on each FAT32 partition: on MBR all of them, on GPT the System
//      partitions, then the Data ones;
//   3. a disk icon on each Amiga partition ("System" for the default Workbench partition, which
//      goes in the System folder, else "Work"), host by host in the order of their names, left to
//      right in each;
//   4. a drawer icon for each package folder that asks for one (every folder is made).
// Disk icons are placed in a column from (15, 4), 64 apart, starting a new column 64 to the right
// when the next one would pass the bottom of the Workbench screen; their drawer window comes from
// the DiskIcons row. Drawer icons keep the default icon's position.
//
// As in the current imager, one icon object per default icon is changed and saved for each task,
// so what a task doesn't set comes from the last task that used the same default icon.
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.InputData;
using AmigaIconKit;

namespace Emu68Imager.Core.Install;

public static class FolderIcons
{
    // Settings.AmigaDiskIcon* in the current imager.
    public const int FirstX = 15, FirstY = 4, IconWidth = 64, IconHeight = 64;

    private sealed record IconTask(AmigaIconType Type, string DiskType, string IconType, string Drive, string AmigaPath);

    /// <param name="choices">The Kickstart version and icon set pick the DiskIcons rows.</param>
    /// <param name="folders">The package folders (<see cref="PackageFiles.Folders"/>).</param>
    /// <param name="defaultIcons">From <see cref="OsInstaller.Install"/>.</param>
    /// <param name="screenHeight">Height of the Workbench screen mode.</param>
    /// <exception cref="InvalidOperationException">No DiskIcons row or default icon for an icon.</exception>
    public static void Write(InputDataSheet sheet, FileChoices choices, DiskLayout layout, IEnumerable<PackageFolder> folders,
        IReadOnlyList<DefaultIcon> defaultIcons, InterimDrives drives, int screenHeight)
    {
        var tasks = new List<IconTask>();
        var amiga = AmigaPartitions(layout).ToList();
        foreach (var partition in amiga)
            if (partition.ImportedFilesPath.Length > 0 && Directory.Exists(partition.ImportedFilesPath))
                tasks.Add(new IconTask(AmigaIconType.Drawer, "Amiga", "NewFolder", partition.Amiga!.VolumeName, "ImportedFiles.info"));

        var diskType = layout.Type == DiskType.Mbr ? "MBR" : "GPT";
        foreach (var partition in Fat32Partitions(layout))
            tasks.Add(new IconTask(AmigaIconType.Disk, diskType, "Data", partition.VolumeName, "disk.info"));

        foreach (var partition in amiga)
            tasks.Add(partition.IsDefault
                ? new IconTask(AmigaIconType.Disk, "Amiga", "System", Disk.Writing.InterimFiles.WorkbenchFolderName, "disk.info")
                : new IconTask(AmigaIconType.Disk, "Amiga", "Work", partition.Amiga!.VolumeName, "disk.info"));

        foreach (var folder in folders)
        {
            drives.CreateFolder(drives.PathOf(folder.Drive, folder.Path));
            if (folder.CreateIcon)
                tasks.Add(new IconTask(AmigaIconType.Drawer, "Amiga", "NewFolder", folder.Drive, folder.Path + ".info"));
        }

        var rows = sheet["DiskIcons"].Where(r => PackageFiles.IsFor(r, choices)).ToList();
        var objects = new Dictionary<DefaultIcon, AmigaIconData>();
        int x = FirstX, y = FirstY;
        foreach (var task in tasks)
        {
            var row = rows.FirstOrDefault(r => Has(r["DiskType"], task.DiskType) && Has(r["IconType"], task.IconType))
                ?? throw new InvalidOperationException($"The input data has no {task.IconType} icon for {task.DiskType} drives.");
            var source = defaultIcons.FirstOrDefault(i =>
                             i.SourceLocation.Equals(row["IconSource"], StringComparison.OrdinalIgnoreCase)
                             && i.SourcePath.Equals(row["FilestoInstall"], StringComparison.OrdinalIgnoreCase))
                         ?? throw new InvalidOperationException($"The icon {row["FilestoInstall"]} from {row["IconSource"]} wasn't found.");
            if (!objects.TryGetValue(source, out var icon))
                objects[source] = icon = AmigaIconEngine.ReadIcon(source.Icon);

            icon.IconType = task.Type;
            if (task.Type == AmigaIconType.Disk)
            {
                icon.CurrentX = x;
                icon.CurrentY = y;
                icon.DrawerX = row.GetInt("DrawerX");
                icon.DrawerY = row.GetInt("DrawerY");
                icon.DWidth = row.GetInt("DWidth");
                icon.DHeight = row.GetInt("DHeight");
                if (y + IconHeight + IconHeight > screenHeight)
                {
                    x += IconWidth;
                    y = FirstY;
                }
                else
                    y += IconHeight;
            }
            drives.Write(drives.PathOf(task.Drive, task.AmigaPath), AmigaIconEngine.ToBytes(icon));
        }
    }

    // Get-AllGUIPartitionBoundaries -Amiga: hosts in the order of their names ("..._MBR_10" before
    // "..._MBR_2", as Get-Variable lists them), each host's partitions left to right.
    private static IEnumerable<Partition> AmigaPartitions(DiskLayout layout) => layout.AmigaHosts
        .OrderBy(h => h.SaveName + "_AmigaDisk", StringComparer.InvariantCultureIgnoreCase)
        .SelectMany(h => h.Children!.Partitions.OrderBy(p => p.StartBytes));

    // Get-CombinedSystemDataFAT32Partitions.
    private static IEnumerable<Partition> Fat32Partitions(DiskLayout layout)
    {
        var fat32 = layout.Area.Partitions.Where(p => p.Kind == PartitionKind.Fat32).OrderBy(p => p.StartBytes).ToList();
        return layout.Type == DiskType.Mbr
            ? fat32
            : fat32.Where(p => p.Code == "System").Concat(fat32.Where(p => p.Code == "Data"));
    }

    // PowerShell's ($list -split '\s*,\s*') -contains $value.
    private static bool Has(string list, string value) =>
        list.Split(',', StringSplitOptions.TrimEntries).Contains(value, StringComparer.OrdinalIgnoreCase);
}
