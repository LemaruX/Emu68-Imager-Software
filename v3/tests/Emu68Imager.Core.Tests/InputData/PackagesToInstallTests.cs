// Which packages a set-up installs. The expected lists were made by running the current imager's
// own Get-SelectablePackages and Get-PackagestoInstall on the same input data
// (docs/original-imager-tests/New-PackageFixtures.ps1), so each case here must match its settings.
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.InputData;

public class PackagesToInstallTests
{
    private static readonly InputDataSheet Sheet = InputDataSheet.LoadSnapshot();

    public static TheoryData<string, PackageContext, string[], string[]> Cases() => new()
    {
        {
            "release-roadshow",
            new PackageContext("3.2.3", "Release", "Roadshow - Demo", false, "") { MuiVersion = "3.8", DiskType = "MBR" },
            [], []
        },
        {
            "wip-everything",
            new PackageContext("3.2.3", "WIP", "lwip-amiga", true, "4.x")
                { MuiVersion = "5.0", AhiVersion = "6.0", DiskType = "GPT", FullPicasso96 = true },
            ["AmigaAmp", "HippoPlayer"], ["Amelinium"]
        },
        {
            "ws31-miami-full",
            new PackageContext("3.1", "Release", "Miami - Demo", false, "")
                { MuiVersion = "3.8", AhiVersion = "4.18", DiskType = "MBR", FullPicasso96 = true, MiamiFiles = true },
            [], []
        },
        {
            "ws32-roadshow-full",
            new PackageContext("3.2", "Release", "Roadshow - Demo", false, "") { MuiVersion = "3.8", DiskType = "MBR", RoadshowFiles = true },
            [], []
        },
        {
            // A settings file can have a Poseidon version with USB off; the current imager still installs Poseidon.
            "ws39-no-network-poseidon-without-usb",
            new PackageContext("3.9", "WIP", "", false, "6.x") { MuiVersion = "3.8", DiskType = "MBR" },
            [], []
        },
        {
            "emu68-only",
            new PackageContext("3.2.3", "WIP", "Roadshow - Demo", true, "4.x")
                { MuiVersion = "3.8", AhiVersion = "6.0", DiskType = "GPT", InstallOsFiles = false },
            [], []
        },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_same_packages_as_the_current_imager(string name, PackageContext context, string[] ticked, string[] unticked)
    {
        // The Software page starts with the default installs ticked; the user then changes some.
        var onPage = PackageCatalog.Selectable(Sheet, context)
            .Where(p => (p.DefaultSelected || ticked.Contains(p.Name)) && !unticked.Contains(p.Name))
            .Select(p => p.Name);

        var actual = PackageCatalog.ToInstall(Sheet, context, onPage)
            .Select(p => $"{p.Name};{p.Type};{p.Selected}")
            .Order(StringComparer.Ordinal);

        var expected = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "InputData", "Fixtures", $"{name}.txt"))
            .Where(l => l.Length > 0).Order(StringComparer.Ordinal);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void A_ticked_package_the_page_doesnt_offer_is_not_installed()
    {
        var context = new PackageContext("3.2.3", "Release", "", false, "");

        var packages = PackageCatalog.ToInstall(Sheet, context, ["ClassAct"]);   // only for Workbench 3.1

        Assert.DoesNotContain(packages, p => p.Name == "ClassAct" && p.Selected);
    }
}
