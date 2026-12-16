// Size rules for partitions: smallest sizes, default sizes for new partitions, and how
// sizes are rounded.
//
// The numbers here are placeholders. In the current imager they come from the DiskTypes,
// PartitionTypes and DiskDefaults sheets of the input data; v3 will read them from there too.
namespace Emu68Imager.Core.Disk;

public sealed record DiskRules
{
    // Every start and size is a multiple of this.
    public long AlignBytes { get; init; } = ByteSize.MiB;

    public long Fat32MinimumBytes { get; init; } = 100 * ByteSize.MiB;
    public long AmigaHostMinimumBytes { get; init; } = 100 * ByteSize.MiB;
    public long AmigaMinimumBytes { get; init; } = 10 * ByteSize.MiB;

    public long Fat32DefaultAddBytes { get; init; } = 1 * ByteSize.GiB;
    public long AmigaHostDefaultAddBytes { get; init; } = 4 * ByteSize.GiB;
    public long AmigaDefaultAddBytes { get; init; } = 1 * ByteSize.GiB;

    // Default sizes when a new disk is set up.
    public long Emu68BootDefaultBytes { get; init; } = 1 * ByteSize.GiB;
    public long WorkbenchDefaultBytes { get; init; } = 1 * ByteSize.GiB;
    public long AmigaHostDefaultMaximumBytes { get; init; } = 8 * ByteSize.GiB;

    // Space an ID 76 partition loses to the Amiga disk header (the RDB).
    public long RdbOverheadBytes { get; init; } = 2 * ByteSize.MiB;

    public static DiskRules Placeholder { get; } = new();

    public long MinimumBytes(PartitionKind kind) => kind switch
    {
        PartitionKind.Fat32 => Fat32MinimumBytes,
        PartitionKind.AmigaHost => AmigaHostMinimumBytes,
        _ => AmigaMinimumBytes,
    };

    public long DefaultAddBytes(PartitionKind kind) => kind switch
    {
        PartitionKind.Fat32 => Fat32DefaultAddBytes,
        PartitionKind.AmigaHost => AmigaHostDefaultAddBytes,
        _ => AmigaDefaultAddBytes,
    };

    public long AlignDown(long bytes) => bytes / AlignBytes * AlignBytes;
}
