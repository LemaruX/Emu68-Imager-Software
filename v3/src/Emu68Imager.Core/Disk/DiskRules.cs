// How sizes and starts are rounded in one partition area. The disk itself is in 512-byte
// sectors; inside an Amiga host, Amiga partitions are in whole cylinders (as the current imager:
// Get-MBRNearestSizeBytes and Get-AmigaNearestSizeBytes).
namespace Emu68Imager.Core.Disk;

public sealed record DiskRules(long AlignBytes)
{
    public static DiskRules Disk { get; } = new(DiskSetup.SectorBytes);
    public static DiskRules Amiga { get; } = new(DiskSetup.CylinderBytes);

    public long AlignDown(long bytes) => bytes / AlignBytes * AlignBytes;
    public long AlignUp(long bytes) => (bytes + AlignBytes - 1) / AlignBytes * AlignBytes;
}
