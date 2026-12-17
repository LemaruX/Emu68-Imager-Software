// The files each package installs. The expected lists were made by running the current imager's
// own Get-InputFileCSV on the same rows (docs/original-imager-tests/New-PackageFileFixtures.ps1).
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.InputData;

public class PackageFilesTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "InputData", "Fixtures", name);

    private static readonly InputDataSheet Sheet =
        InputDataSheet.Parse(File.ReadAllText(Fixture("package-files-sheet.txt")), InputDataSheet.ImagerVersion);

    // As the Packages table spells them; PackagestoInstall spells some differently (WhdLoadWrapper, XSysInfo).
    private static readonly string[] Packages = ["AHI 4.18", "AmigaAmp", "AuxFiles", "DirectoryOpus", "HippoPlayer", "WHDLoadWrapper", "xSysInfo"];

    private static IEnumerable<string> Lines(IEnumerable<PackageFile> files) => files.Select(f =>
        $"{f.PackageName};{f.SourceType};{f.SourceLocation};{f.SourcePath};{f.ArchiveInArchive};{f.Drive};{f.DestinationPath};{(f.ModifyInfoFile ? "TRUE" : "")}");

    private static IEnumerable<string> Expected(string name) =>
        File.ReadAllLines(Fixture($"{name}.txt")).Where(l => l.Length > 0);

    [Fact]
    public void Workbench_3_2_3_with_glowicons_three_languages_and_moved_packages()
    {
        var files = PackageFiles.For(Sheet, Packages, new FileChoices("3.2.3", ["English", "Danish", "German"], "GlowIcons"),
        [
            new("AmigaAmp", "System", @"Programs\AmigaAMP", "System", @"Music\AmigaAMP"),
            new("DirectoryOpus", "System", @"Programs\DOpus", "Work", @"Programs\DOpus"),
            new("HippoPlayer", "System", @"Programs\HippoPlayer", "Work", "Hippo"),
        ]);

        Assert.Equal(Expected("files-ws323-glowicons-moved"), Lines(files));
    }

    [Fact]
    public void Workbench_3_1_with_standard_icons_and_english_only()
    {
        var files = PackageFiles.For(Sheet, Packages, new FileChoices("3.1", ["English"], "Standard"), []);

        Assert.Equal(Expected("files-ws31-standard"), Lines(files));
    }

    [Fact]
    public void A_second_move_uses_the_new_folder()
    {
        var choices = new FileChoices("3.2.3", ["English"], "GlowIcons");
        PackageFiles.For(Sheet, ["AmigaAmp"], choices, [new("AmigaAmp", "System", @"Programs\AmigaAMP", "System", @"Music\AmigaAMP")]);

        var files = PackageFiles.For(Sheet, ["AmigaAmp"], choices, [new("AmigaAmp", "System", @"Programs\AmigaAMP", "System", @"Tools\AmigaAMP")]);

        Assert.Contains(files, f => f.DestinationPath == @"Tools\AmigaAMP\AmigaAMP.info");
    }
}
