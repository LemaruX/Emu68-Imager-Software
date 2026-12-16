using Emu68Imager.Core.Disk;

namespace Emu68Imager.Core.Tests.Disk;

public class TargetDisksTests
{
    [Fact]
    public void Only_removable_or_USB_disks_with_media_are_offered_and_never_the_system_disk()
    {
        var found = new[]
        {
            new FoundDisk("Disk 0", "Samsung SSD 980", 500_107_862_016, false, false, @"\disk0", true),
            new FoundDisk("Disk 1", "WD Elements", 2_000_398_934_016, false, true, @"\disk1", false),
            new FoundDisk("Disk 2", "Generic SD Card", 15_931_539_456, true, false, @"\disk2", false),
            new FoundDisk("Disk 3", "Card reader, no card", 0, true, false, @"\disk3", false),
            new FoundDisk("Disk 4", "Msft Virtual Disk", 8_589_934_592, true, false, @"\disk4", false),
            new FoundDisk("Disk 5", "USB stick holding the imager", 32_000_000_000, true, true, @"\disk5", true),
        };

        var disks = TargetDisks.From(found);

        Assert.Equal([@"\disk1", @"\disk2"], disks.Select(d => d.OutputPath));
        Assert.Equal(15_931_539_456 - 3076 * 1024, disks[1].SizeBytes);
        Assert.Equal("Disk 2 Generic SD Card 14.834GiB", disks[1].FriendlyName);
    }
}
