// The steps that set up a disk or image, one per HST Imager command, in the order the current
// imager runs them. Each step's CommandText is the hst.imager command line it matches, so the log
// reads like the current imager's and tests can compare the two.
using System.Globalization;
using System.Text.Json.Serialization;

namespace Emu68Imager.Core.Disk.Writing;

// Steps are saved to a file for the elevated disk writer (DiskJob), so each kind has a name there.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "Step")]
[JsonDerivedType(typeof(CreateImageStep), "CreateImage")]
[JsonDerivedType(typeof(WriteImageStep), "WriteImage")]
[JsonDerivedType(typeof(InitPartitionTableStep), "InitPartitionTable")]
[JsonDerivedType(typeof(AddTablePartitionStep), "AddTablePartition")]
[JsonDerivedType(typeof(FormatFat32Step), "FormatFat32")]
[JsonDerivedType(typeof(RdbInitStep), "RdbInit")]
[JsonDerivedType(typeof(RdbAddFileSystemStep), "RdbAddFileSystem")]
[JsonDerivedType(typeof(RdbAddPartitionStep), "RdbAddPartition")]
[JsonDerivedType(typeof(RdbFormatStep), "RdbFormat")]
[JsonDerivedType(typeof(MakeDirectoryStep), "MakeDirectory")]
[JsonDerivedType(typeof(CopyFilesStep), "CopyFiles")]
public abstract record DiskStep
{
    /// <summary>The hst.imager command line this step matches, for the log.</summary>
    [JsonIgnore]
    public abstract string CommandText { get; }

    public override string ToString() => CommandText;

    protected static string Q(string path) => $"\"{path}\"";
    protected static string N(long value) => value.ToString(CultureInfo.InvariantCulture);
    protected static string TableName(DiskType type) => type == DiskType.Gpt ? "gpt" : "mbr";
}

/// <summary>Make an empty image file of the disk's size.</summary>
public sealed record CreateImageStep(string ImagePath, long SizeBytes) : DiskStep
{
    public override string CommandText => $"create disk {Q(ImagePath)} {N(SizeBytes)}";
}

/// <summary>
/// Write an image file to the start of a disk, every sector of it. The current imager writes a
/// blank 5 MiB file to a physical disk first, to wipe the old partition table and anything
/// at the start of the disk.
/// </summary>
public sealed record WriteImageStep(string SourcePath, string DiskPath) : DiskStep
{
    public override string CommandText => $"write {Q(SourcePath)} {DiskPath} --skip-unused-sectors FALSE";
}

/// <summary>Write an empty MBR or GPT partition table.</summary>
public sealed record InitPartitionTableStep(DiskType Type, string DiskPath) : DiskStep
{
    public override string CommandText => $"{TableName(Type)} init {Q(DiskPath)}";
}

/// <summary>
/// Add a partition to the MBR or GPT table. <paramref name="TableCode"/> is the sheet's
/// PartitionCode (0xB, 0x76 or a GUID). GPT partitions also have a name.
/// </summary>
public sealed record AddTablePartitionStep(DiskType Type, string DiskPath, string TableCode, string Name,
    long SizeBytes, long StartSector) : DiskStep
{
    public override string CommandText => Type == DiskType.Gpt
        ? $"gpt part add {Q(DiskPath)} {TableCode} {Name} {N(SizeBytes)} --start-sector {N(StartSector)}"
        : $"mbr part add {Q(DiskPath)} {TableCode} {N(SizeBytes)} --start-sector {N(StartSector)}";
}

/// <summary>Format an MBR or GPT partition as FAT32.</summary>
public sealed record FormatFat32Step(DiskType Type, string DiskPath, int PartitionNumber, string VolumeName) : DiskStep
{
    public override string CommandText => Type == DiskType.Gpt
        ? $"gpt part format {Q(DiskPath)} {PartitionNumber} Fat32 {VolumeName}"
        : $"mbr part format {Q(DiskPath)} {PartitionNumber} {VolumeName}";
}

/// <summary>Write an empty Rigid Disk Block in an Amiga host partition.</summary>
public sealed record RdbInitStep(string HostPath) : DiskStep
{
    public override string CommandText => $"rdb init {Q(HostPath)}";
}

/// <summary>Store an Amiga file system in the Rigid Disk Block, for one DOS type (e.g. PFS3).</summary>
public sealed record RdbAddFileSystemStep(string HostPath, string FileSystemPath, string DosType) : DiskStep
{
    public override string CommandText => $"rdb filesystem add {Q(HostPath)} {Q(FileSystemPath)} {DosType}";
}

/// <summary>Add an Amiga partition. Buffers, max transfer, mask and priority are the settings' text.</summary>
public sealed record RdbAddPartitionStep(string HostPath, string DeviceName, string DosType, long SizeBytes,
    string Buffers, string MaxTransfer, string Mask, bool NoMount, bool Bootable, string Priority) : DiskStep
{
    public override string CommandText =>
        $"rdb part add {Q(HostPath)} {DeviceName} {DosType} {N(SizeBytes)} --buffers {Buffers} --max-transfer {MaxTransfer} " +
        $"--mask {Mask} --no-mount {(NoMount ? "True" : "False")} --bootable {(Bootable ? "True" : "False")} --boot-priority {Priority}";
}

/// <summary>Format an Amiga partition with the file system of its DOS type.</summary>
public sealed record RdbFormatStep(string HostPath, int PartitionNumber, string VolumeName) : DiskStep
{
    public override string CommandText => $"rdb part format {Q(HostPath)} {PartitionNumber} {VolumeName}";
}

/// <summary>Make a folder on a partition.</summary>
public sealed record MakeDirectoryStep(string Path) : DiskStep
{
    public override string CommandText => $"fs mkdir {Q(Path)}";
}

/// <summary>
/// Copy every file and folder in <paramref name="SourceFolder"/> to a partition. With
/// <paramref name="UaeFsDb"/>, Amiga file names and protection bits are read from the
/// _UAEFSDB.___ files the imager writes alongside them.
/// </summary>
public sealed record CopyFilesStep(string SourceFolder, string Destination, bool UaeFsDb) : DiskStep
{
    public override string CommandText =>
        $"fs copy {Q(System.IO.Path.Combine(SourceFolder, "*"))} {Q(Destination)} --makedir TRUE --recursive TRUE " +
        $"{(UaeFsDb ? "--uaemetadata UaeFsDb " : "")}--force TRUE";
}
