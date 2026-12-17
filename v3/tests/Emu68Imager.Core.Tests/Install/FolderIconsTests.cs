// Folders and icons for drives and new drawers. That FolderIcons writes the same files as the
// current imager's Write-FoldersandIcons was checked with the default icons from real install media
// (see AGENTS.md); these tests use icons made here, told apart by their default tool.
using AmigaIconKit;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;

namespace Emu68Imager.Core.Tests.Install;

public sealed class FolderIconsTests : IDisposable
{
    private const long GiB = 1L << 30;
    private static readonly InputDataSheet Sheet = InputDataSheet.LoadSnapshot();
    private static readonly FileChoices Glow32 = new("3.2", ["English"], "GlowIcons");

    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    private readonly InterimDrives _drives;

    public FolderIconsTests() => _drives = new InterimDrives(Path.Combine(_dir.FullName, "drives"));

    public void Dispose() => _dir.Delete(recursive: true);

    private static DefaultIcon Icon(string sourcePath, string tool) =>
        new("GlowIcons3_2", sourcePath, AmigaIconEngine.ToBytes(new AmigaIconData { DefaultTool = tool, CurrentX = 7, CurrentY = 9 }));

    // The GlowIcons default icons the DiskIcons rows for 3.2 name.
    private static readonly DefaultIcon[] GlowIcons =
    [
        Icon("Disk.Info", "system"),
        Icon(@"Prefs\Env-Archive\Sys\def_harddisk.info", "harddisk"),
        Icon(@"Prefs\Env-Archive\Sys\def_drawer.info", "drawer"),
    ];

    private AmigaIconData Read(string drive, string path) =>
        AmigaIconEngine.ReadIcon(File.ReadAllBytes(_drives.PathOf(drive, path)));

    private void Write(DiskLayout layout, int screenHeight, params PackageFolder[] folders) =>
        FolderIcons.Write(Sheet, Glow32, layout, folders, GlowIcons, _drives, screenHeight);

    [Fact]
    public void Disk_icons_go_down_a_column_and_start_a_new_one_before_the_bottom_of_the_screen()
    {
        var layout = DiskLayout.CreateDefault(DiskSetup.For(DiskType.Mbr, Sheet), 16 * GiB);
        var host = layout.AmigaHosts.Single();
        host.Children!.Resize(host.Children.Partitions[1], 1 * GiB);
        var extra = layout.AddAmigaPartition(host, AddPosition.AtEnd, null, 1 * GiB)!;

        Write(layout, 256);

        // FAT32 first, then the Amiga partitions left to right; 4 + 64 + 64 > 256 starts a new column.
        var boot = layout.Area.Partitions[0];
        var work = host.Children.Partitions[1];
        Assert.Equal((AmigaIconType.Disk, 15, 4, "harddisk"), Summary(Read(boot.VolumeName, "disk.info")));
        Assert.Equal((AmigaIconType.Disk, 15, 68, "system"), Summary(Read("System", "disk.info")));
        Assert.Equal((AmigaIconType.Disk, 15, 132, "harddisk"), Summary(Read(work.Amiga!.VolumeName, "disk.info")));
        Assert.Equal((AmigaIconType.Disk, 79, 4, "harddisk"), Summary(Read(extra.Amiga!.VolumeName, "disk.info")));
    }

    [Fact]
    public void Disk_icons_get_the_drawer_window_from_the_DiskIcons_row()
    {
        Write(DiskLayout.CreateDefault(DiskSetup.For(DiskType.Mbr, Sheet), 16 * GiB), 600);

        var system = Read("System", "disk.info");   // GlowIcons System row: 50, 50, 533, 160
        Assert.Equal((50, 50, 533, 160), (system.DrawerX, system.DrawerY, system.DWidth, system.DHeight));
        var work = Read("Work", "disk.info");       // Work row: 50, 50, 500, 160
        Assert.Equal((50, 50, 500, 160), (work.DrawerX, work.DrawerY, work.DWidth, work.DHeight));
    }

    [Fact]
    public void Every_package_folder_is_made_and_gets_a_drawer_icon_only_if_it_asks_for_one()
    {
        Write(DiskLayout.CreateDefault(DiskSetup.For(DiskType.Mbr, Sheet), 16 * GiB), 600,
            new PackageFolder("Work", @"Programs\Tool", true), new PackageFolder("System", @"Programs\NoIcon", false));

        Assert.True(Directory.Exists(_drives.PathOf("Work", @"Programs\Tool")));
        Assert.True(Directory.Exists(_drives.PathOf("System", @"Programs\NoIcon")));
        Assert.False(File.Exists(_drives.PathOf("System", @"Programs\NoIcon.info")));
        // A drawer icon keeps the default icon's own position.
        Assert.Equal((AmigaIconType.Drawer, 7, 9, "drawer"), Summary(Read("Work", @"Programs\Tool.info")));
    }

    [Fact]
    public void An_Amiga_partition_with_imported_files_gets_an_ImportedFiles_drawer_icon()
    {
        var layout = DiskLayout.CreateDefault(DiskSetup.For(DiskType.Mbr, Sheet), 16 * GiB);
        var host = layout.AmigaHosts.Single();
        host.Children!.Resize(host.Children.Partitions[1], 1 * GiB);
        var gone = layout.AddAmigaPartition(host, AddPosition.AtEnd, null, 1 * GiB)!;
        host.Children.Partitions[1].ImportedFilesPath = _dir.FullName;
        gone.ImportedFilesPath = Path.Combine(_dir.FullName, "no longer there");

        Write(layout, 600);

        Assert.Equal("drawer", Read(host.Children.Partitions[1].Amiga!.VolumeName, "ImportedFiles.info").DefaultTool);
        Assert.False(File.Exists(_drives.PathOf(gone.Amiga!.VolumeName, "ImportedFiles.info")));
    }

    [Fact]
    public void A_missing_default_icon_stops_with_its_name()
    {
        var error = Assert.Throws<InvalidOperationException>(() => FolderIcons.Write(Sheet, Glow32,
            DiskLayout.CreateDefault(DiskSetup.For(DiskType.Mbr, Sheet), 16 * GiB), [], [GlowIcons[1]], _drives, 600));
        Assert.Contains("Disk.Info", error.Message);
    }

    private static (AmigaIconType, int, int, string) Summary(AmigaIconData icon) =>
        (icon.IconType, icon.CurrentX, icon.CurrentY, icon.DefaultTool);
}
