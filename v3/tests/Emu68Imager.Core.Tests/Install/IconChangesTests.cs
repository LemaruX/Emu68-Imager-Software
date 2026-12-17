// Changing the icons the install steps kept. That IconChanges writes the same icons as the current
// imager's Update-Infofiles (with the fix for issue 22) was checked with real install media (see
// AGENTS.md); these tests use icons and a SupportingFiles.zip made here.
using System.Text;
using AmigaIconKit;
using Emu68Imager.Core.Archives;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Tests.Archives;

namespace Emu68Imager.Core.Tests.Install;

public sealed class IconChangesTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    private readonly InterimDrives _drives;
    private readonly string _supporting;

    public IconChangesTests()
    {
        _drives = new InterimDrives(Path.Combine(_dir.FullName, "drives"));
        _supporting = Path.Combine(_dir.FullName, "SupportingFiles.zip");
        TestArchives.Zip(_supporting,
            ("AmigaFiles/Tools/Pi3.info.txt", Encoding.UTF8.GetBytes(
                "OldValue;NewValue\nSCSI_DEVICE_NAME=scsi.device;SCSI_DEVICE_NAME=brcm-sdhc.device\n;(SCSI_DEVICE_NAME=scsi.device)\n")),
            ("AmigaFiles/Devs/SD0.info.txt", Encoding.UTF8.GetBytes("OldValue;NewValue\n;ACTIVATE=1")));
    }

    public void Dispose() => _dir.Delete(recursive: true);

    private IconToChange Icon(string drive, string path, params string[] toolTypes)
    {
        var icon = new AmigaIconData { IconType = AmigaIconType.Tool };
        icon.ToolTypes.AddRange(toolTypes);
        return new IconToChange(AmigaIconEngine.ToBytes(icon), "Install3_1", "HDTools/HDToolbox.info", _drives.PathOf(drive, path));
    }

    private void Write(IconToChange icon, params InfoFileChange[] changes)
    {
        using var zip = PackageArchive.Open(_supporting);
        IconChanges.Write([icon], changes, zip, _drives);
    }

    private AmigaIconData Read(IconToChange icon) => AmigaIconEngine.ReadIcon(File.ReadAllBytes(icon.DestinationPath));

    [Fact]
    public void Modify_changes_the_tool_types_that_match_an_old_value_ignoring_case()
    {
        var icon = Icon("System", @"Tools\HDToolBoxPi3.info", "scsi_device_name=SCSI.device", "SCSI_MAX_LUN=7");

        Write(icon, new InfoFileChange("System", @"Tools\HDToolBoxPi3.info", "FALSE", "Modify", @"Tools\Pi3.info.txt"));

        // The line with no OldValue adds nothing.
        Assert.Equal(["SCSI_DEVICE_NAME=brcm-sdhc.device", "SCSI_MAX_LUN=7"], Read(icon).ToolTypes);
        Assert.Equal(AmigaIconType.Tool, Read(icon).IconType);
    }

    [Fact]
    public void Replace_gives_the_new_values_and_the_icon_type_changes_when_asked()
    {
        var icon = Icon("System", @"Devs\DosDrivers\SD0.info", "DEVICE=old", "UNIT=0");

        Write(icon, new InfoFileChange("System", @"Devs\DosDrivers\SD0.info", "Project", "Replace", @"Devs\SD0.info.txt"));

        Assert.Equal(["ACTIVATE=1"], Read(icon).ToolTypes);
        Assert.Equal(AmigaIconType.Project, Read(icon).IconType);
    }

    [Fact]
    public void An_icon_on_another_drive_is_found_by_its_rows_drive()
    {
        var icon = Icon("Work", @"Programs\DOpus\DirectoryOpus.info", "SCSI_DEVICE_NAME=scsi.device");

        Write(icon, new InfoFileChange("Work", @"Programs\DOpus\DirectoryOpus.info", "FALSE", "Modify", @"Tools\Pi3.info.txt"));

        Assert.Equal(["SCSI_DEVICE_NAME=brcm-sdhc.device"], Read(icon).ToolTypes);
    }

    [Fact]
    public void An_icon_without_a_row_stops_with_its_path()
    {
        var icon = Icon("Work", @"Programs\DOpus\DirectoryOpus.info");

        var error = Assert.Throws<InvalidOperationException>(() =>
            Write(icon, new InfoFileChange("System", @"Programs\DOpus\DirectoryOpus.info", "FALSE", "Modify", @"Tools\Pi3.info.txt")));
        Assert.Contains("DirectoryOpus.info", error.Message);
    }

    [Fact]
    public void A_moved_packages_rows_move_with_it_and_unticked_packages_have_none()
    {
        var sheet = InputDataSheet.LoadSnapshot();
        var moved = new PackageLocation("DirectoryOpus", "System", @"Programs\DOpus", "Work", @"Apps\DOpus");

        var changes = PackageFiles.InfoFileChanges(sheet, ["DirectoryOpus"], "3.2", [moved]);

        var dopus = Assert.Single(changes);
        Assert.Equal(("Work", @"Apps\DOpus\DirectoryOpus.info", "Modify"), (dopus.Drive, dopus.DestinationPath, dopus.ToolTypes));
    }
}
