// The folders made for the installed packages. The expected lists were made by running the
// same steps as the current imager (docs/original-imager-tests/New-PackageFolderFixtures.ps1),
// with every package ticked and none moved, where v3 and the current imager agree.
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.InputData;

public class PackageFoldersTests
{
    private static readonly InputDataSheet Sheet = InputDataSheet.LoadSnapshot();

    private static IReadOnlyList<string> Installed(PackageContext context, bool tickAll = true, params string[] unticked)
    {
        var ticked = PackageCatalog.Selectable(Sheet, context)
            .Where(p => p.InScope && (tickAll || p.DefaultSelected) && !unticked.Contains(p.Name)).Select(p => p.Name);
        return PackageCatalog.ToInstall(Sheet, context, ticked).Where(p => p.Selected).Select(p => p.Name).ToList();
    }

    private static IEnumerable<string> Lines(IEnumerable<PackageFolder> folders) =>
        folders.Select(f => $"{f.Drive};{f.Path};{(f.CreateIcon ? "TRUE" : "")}");

    [Theory]
    [InlineData("folders-ws323-release", "3.2.3", "Release", "Roadshow - Demo", "MBR")]
    [InlineData("folders-ws31-wip-gpt", "3.1", "WIP", "AmiTCPNG", "GPT")]
    public void The_same_folders_as_the_current_imager(string name, string os, string emu68, string network, string disk)
    {
        var context = new PackageContext(os, emu68, network, false, "") { MuiVersion = "3.8", DiskType = disk };

        var folders = PackageFiles.Folders(Sheet, Installed(context), os, []);

        var expected = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "InputData", "Fixtures", $"{name}.txt")).Where(l => l.Length > 0);
        Assert.Equal(expected, Lines(folders));
    }

    [Fact]
    public void An_unticked_package_gets_no_folders()
    {
        var context = new PackageContext("3.2.3", "Release", "", false, "") { MuiVersion = "3.8", DiskType = "MBR" };

        var folders = PackageFiles.Folders(Sheet, Installed(context, false, "AmigaAmp"), "3.2.3",
            [new("AmigaAmp", "System", @"Programs\AmigaAMP", "Work", @"Music\AmigaAMP")]);

        Assert.DoesNotContain(folders, f => f.Path.Contains("AmigaAMP", StringComparison.OrdinalIgnoreCase) || f.Path == "Music");
    }

    [Fact]
    public void A_moved_package_takes_its_folders_with_it()
    {
        var context = new PackageContext("3.2.3", "Release", "", false, "") { MuiVersion = "3.8", DiskType = "MBR" };

        var folders = PackageFiles.Folders(Sheet, Installed(context), "3.2.3",
            [new("AmigaAmp", "System", @"Programs\AmigaAMP", "Work", @"Music\AmigaAMP")]);

        Assert.DoesNotContain(folders, f => f.Path.StartsWith(@"Programs\AmigaAMP", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(new PackageFolder("Work", @"Music\AmigaAMP\Recordings", false), folders);
        Assert.Contains(new PackageFolder("Work", "Music", true), folders);
        Assert.Contains(new PackageFolder("Work", @"Music\AmigaAMP", true), folders);
    }
}
