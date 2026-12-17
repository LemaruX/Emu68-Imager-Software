// Turns a disk layout into the steps that set the disk up, as the current imager does in
// Get-NewDiskorImageCommands, Initialize-GPTMBRDisk and Get-DiskStructurestoMBRGPTDiskorImageCommands:
//   1. make the image file, or, for a physical disk, wipe its first 5 MiB;
//   2. write the MBR or GPT table;
//   3. add each partition, left to right (start sector = start / 512 + FirstPartitionStartSector),
//      and format the FAT32 ones;
//   4. for each Amiga host: write the Rigid Disk Block, add the file system for each DOS type its
//      partitions use, then add and format each Amiga partition, left to right, and copy in any
//      imported files (to an ImportedFiles folder);
//   5. copy the files prepared in the interim folders (Get-CopyFilestoDiskCommands): each FAT32
//      partition's folder (named by its volume name), then, when the OS is installed, each Amiga
//      partition's folder ("System" for the default Workbench partition, else its volume name).
//      Amiga names and protection bits come from the _UAEFSDB.___ files in those folders.
//
// Two things differ from the current imager, because its commands fail there
// (docs/ORIGINAL-IMAGER-ISSUES.md, items 11 and 12):
//   - GPT partitions are added with a name and formatted with a type, as HST Imager's GPT commands need.
//   - FAT32 partitions are numbered by their place on the disk, not by counting FAT32 partitions only.
//   - On GPT the Data partitions are copied too: the current imager makes their interim folders
//     (Add-InterimDriveFolders) but its copy step leaves them out.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Emu68Imager.Core.Disk.Writing;

public sealed class DiskWritePlan
{
    private DiskWritePlan(List<DiskStep> steps, List<string> problems)
    {
        Steps = steps;
        Problems = problems;
    }

    public IReadOnlyList<DiskStep> Steps { get; }

    /// <summary>Why the disk can't be written as it is (e.g. a file system file is missing). Empty when it can.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>Notes for the log that don't stop the write (e.g. an imported files folder that no longer exists).</summary>
    public List<string> Notes { get; } = [];

    /// <summary>The path HST Imager uses for partition <paramref name="number"/> of the disk's table, e.g. disk.img\mbr\2.</summary>
    public static string PartitionPath(string diskPath, DiskType type, int number) =>
        Path.Combine(diskPath, type == DiskType.Gpt ? "gpt" : "mbr", number.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>The path of an Amiga partition by device name, e.g. disk.img\mbr\2\rdb\SDH0.</summary>
    public static string AmigaPartitionPath(string hostPath, string deviceName) => Path.Combine(hostPath, "rdb", deviceName);

    /// <summary>
    /// The steps to write <paramref name="layout"/> to a new image file.
    /// </summary>
    /// <param name="fileSystems">The file system file for each DOS type, keyed as the sheet writes it (e.g. "PFS\3").</param>
    /// <param name="files">Where the prepared files are; null to write the partitions only.</param>
    public static DiskWritePlan ForImage(DiskLayout layout, string imagePath, IReadOnlyDictionary<string, string> fileSystems,
        InterimFiles? files = null)
    {
        var steps = new List<DiskStep> { new CreateImageStep(imagePath, layout.DiskSizeBytes) };
        var problems = new List<string>();
        var plan = new DiskWritePlan(steps, problems);
        AddStructure(plan, steps, problems, layout, imagePath, fileSystems);
        if (files is not null) AddFileCopies(steps, layout, imagePath, files);
        return plan;
    }

    /// <summary>The size of the blank file written to the start of a disk to wipe it ("blank Clean.vhd 5mb").</summary>
    public const long WipeBytes = 5L * 1024 * 1024;

    /// <summary>
    /// The steps to write <paramref name="layout"/> to a physical disk, as the current imager does:
    /// make a blank 5 MiB file, write it to the start of the disk, then set the disk up.
    /// </summary>
    /// <param name="diskPath">The disk as HST Imager names it: \disk2 on Windows, /dev/sdb elsewhere.</param>
    /// <param name="wipeFile">Where to make the blank file (Temp\Clean.vhd in the current imager).</param>
    public static DiskWritePlan ForDisk(DiskLayout layout, string diskPath, string wipeFile,
        IReadOnlyDictionary<string, string> fileSystems, InterimFiles? files = null)
    {
        var steps = new List<DiskStep>
        {
            new CreateImageStep(wipeFile, WipeBytes),
            new WriteImageStep(wipeFile, diskPath),
        };
        var problems = new List<string>();
        var plan = new DiskWritePlan(steps, problems);
        AddStructure(plan, steps, problems, layout, diskPath, fileSystems);
        if (files is not null) AddFileCopies(steps, layout, diskPath, files);
        return plan;
    }

    private static void AddFileCopies(List<DiskStep> steps, DiskLayout layout, string diskPath, InterimFiles files)
    {
        var type = layout.Type;
        var partitions = layout.Area.Partitions;
        for (int i = 0; i < partitions.Count; i++)
            if (partitions[i].Kind == PartitionKind.Fat32)
                steps.Add(new CopyFilesStep(Path.Combine(files.Folder, partitions[i].VolumeName),
                    PartitionPath(diskPath, type, i + 1), UaeFsDb: true));

        if (!files.InstallOsFiles) return;
        for (int i = 0; i < partitions.Count; i++)
        {
            if (partitions[i].Kind != PartitionKind.AmigaHost) continue;
            string hostPath = PartitionPath(diskPath, type, i + 1);
            foreach (var amiga in partitions[i].Children!.Partitions)
            {
                string folder = amiga.IsDefault ? InterimFiles.WorkbenchFolderName : amiga.Amiga!.VolumeName;
                steps.Add(new CopyFilesStep(Path.Combine(files.Folder, folder),
                    AmigaPartitionPath(hostPath, amiga.Amiga!.DeviceName), UaeFsDb: true));
            }
        }
    }

    private static void AddStructure(DiskWritePlan plan, List<DiskStep> steps, List<string> problems, DiskLayout layout,
        string diskPath, IReadOnlyDictionary<string, string> fileSystems)
    {
        var type = layout.Type;
        steps.Add(new InitPartitionTableStep(type, diskPath));

        var partitions = layout.Area.Partitions;
        for (int i = 0; i < partitions.Count; i++)
        {
            var p = partitions[i];
            int number = i + 1;
            var info = layout.Setup.TypeForCode(p.Code, p.IsDefault);
            if (info is null || info.TableCode.Length == 0)
            {
                problems.Add($"Partition {number} ({p.Code}) has no partition type in the input data.");
                continue;
            }
            long startSector = p.StartBytes / DiskSetup.SectorBytes + layout.Setup.FirstPartitionStartSector;
            steps.Add(new AddTablePartitionStep(type, diskPath, info.TableCode, TableName(p), p.SizeBytes, startSector));
            if (p.Kind == PartitionKind.Fat32)
                steps.Add(new FormatFat32Step(type, diskPath, number, p.VolumeName));
        }

        for (int i = 0; i < partitions.Count; i++)
        {
            var host = partitions[i];
            if (host.Kind != PartitionKind.AmigaHost) continue;
            string hostPath = PartitionPath(diskPath, type, i + 1);
            steps.Add(new RdbInitStep(hostPath));

            var amiga = host.Children!.Partitions;
            // One file system per DOS type the partitions use, in the order they first appear.
            foreach (var dosType in amiga.Select(a => a.Amiga!.DosType).Distinct(StringComparer.Ordinal))
            {
                if (fileSystems.TryGetValue(dosType, out var fileSystemPath))
                    steps.Add(new RdbAddFileSystemStep(hostPath, fileSystemPath, HstDosType(dosType)));
                else
                    problems.Add($"No file system was found for DOS type {dosType}.");
            }

            for (int j = 0; j < amiga.Count; j++)
            {
                var a = amiga[j].Amiga!;
                steps.Add(new RdbAddPartitionStep(hostPath, a.DeviceName, HstDosType(a.DosType), amiga[j].SizeBytes,
                    a.Buffers, a.MaxTransfer, a.Mask, NoMount: !a.IsMountable, Bootable: a.IsBootable, a.Priority));
                steps.Add(new RdbFormatStep(hostPath, j + 1, a.VolumeName));

                string imported = amiga[j].ImportedFilesPath;
                if (imported.Length == 0) continue;
                if (!Directory.Exists(imported))
                {
                    plan.Notes.Add($"The imported files folder for {a.DeviceName} no longer exists, so nothing is imported: {imported}");
                    continue;
                }
                string importedFolder = Path.Combine(AmigaPartitionPath(hostPath, a.DeviceName), "ImportedFiles");
                steps.Add(new MakeDirectoryStep(importedFolder));
                steps.Add(new CopyFilesStep(imported, importedFolder, UaeFsDb: false));
            }
        }
    }

    // HST Imager takes DOS types without the backslash the sheet writes ("PFS\3" -> "PFS3").
    internal static string HstDosType(string dosType) => dosType.Replace("\\", "", StringComparison.Ordinal);

    // GPT partitions need a name: the FAT32 volume name, or "Amiga" for an Amiga host.
    private static string TableName(Partition p) => p.Kind == PartitionKind.Fat32 ? p.VolumeName : "Amiga";
}

/// <summary>
/// The interim folders the install files are put in before they are copied to the disk
/// (Settings.InterimAmigaDrives in the current imager): one folder per partition.
/// </summary>
/// <param name="Folder">The folder holding one folder per partition.</param>
/// <param name="InstallOsFiles">When false, only the FAT32 partitions get files (Install OS files is off).</param>
public sealed record InterimFiles(string Folder, bool InstallOsFiles)
{
    /// <summary>The default Workbench partition's folder.</summary>
    public const string WorkbenchFolderName = "System";
}