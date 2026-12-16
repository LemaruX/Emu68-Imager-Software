// Disks for tests, so they never depend on what is plugged into the computer running them.
using Emu68Imager.Core.Disk;

namespace Emu68Imager.App.Tests;

public static class TestDisks
{
    // Disk 2 is the one the full set-up fixture writes to, and big enough for its partitions.
    public static readonly TargetDisk SdCard = new("Disk 2", "Generic SD Card", 16_840_130_560, @"\disk2");
    public static readonly TargetDisk SmallCard = new("Disk 3", "Small SD Card", 4L * 1024 * 1024 * 1024, @"\disk3");

    public static IReadOnlyList<TargetDisk> List() => [SdCard, SmallCard];
}
