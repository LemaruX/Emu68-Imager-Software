using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.InputData;

public class PackageCatalogTests
{
    private static readonly InputDataSheet Sheet = InputDataSheet.LoadSnapshot();

    private static IReadOnlyList<PackageInfo> For(string os = "3.2.3", string emu68 = "Release", string network = "",
        bool usb = false, string poseidon = "") =>
        PackageCatalog.Selectable(Sheet, new PackageContext(os, emu68, network, usb, poseidon));

    [Fact]
    public void Packages_are_sorted_by_the_name_shown()
    {
        var names = For().Select(p => p.DisplayName).ToList();

        Assert.Equal(names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase), names);
    }

    [Fact]
    public void Default_installs_start_ticked_and_others_dont()
    {
        var packages = For();

        Assert.True(packages.Single(p => p.Name == "DirectoryOpus").DefaultSelected);
        Assert.False(packages.Single(p => p.Name == "AmigaAmp").DefaultSelected);
    }

    [Fact]
    public void Only_packages_for_the_chosen_workbench_version_are_offered()
    {
        Assert.Contains(For("3.2.3"), p => p.Name == "Github Downloader");
        Assert.DoesNotContain(For("3.1"), p => p.Name == "Github Downloader");
        Assert.Contains(For("3.1"), p => p.Name == "ClassAct");
        Assert.DoesNotContain(For("3.2.3"), p => p.Name == "ClassAct");
    }

    [Fact]
    public void A_package_with_a_drive_and_folder_can_be_moved_and_one_without_cannot()
    {
        var packages = For();
        var dopus = packages.Single(p => p.Name == "DirectoryOpus");

        Assert.True(dopus.UserDefinablePath);
        Assert.Equal("System", dopus.DefaultDrive);
        Assert.Equal(@"Programs\DOpus", dopus.DefaultPath);
        Assert.False(packages.Single(p => p.Name == "bustest").UserDefinablePath);
    }

    [Fact]
    public void Locale_packages_are_not_in_the_list()
    {
        Assert.DoesNotContain(For(), p => p.Type.StartsWith("Selectable OS"));
    }

    // A small sheet, as the real one has no network or USB packages at this imager version.
    private const string Small = """
        #START_Packages
        Include;MinimumInstallerVersion;InstallerVersionLessThan;KickstartVersion;PackageType;PackageName;PackageNameFriendlyName
        TRUE;2.2;9.9;3.2.3;Selectable Package;Plain;Plain
        TRUE;2.2;9.9;3.2.3;Selectable Package - Network;NetTool;Net tool
        TRUE;2.2;9.9;3.2.3;Selectable Package - USB - DefaultInstall;UsbTool;USB tool
        #START_NetworkStackVersions
        Include;MinimumInstallerVersion;InstallerVersionLessThan;Packages;NetworkStack;Emu68VersionType
        TRUE;2.2;9.9;NetTool, Other;Roadshow - Demo;Release,WIP
        #START_USBStackVersions
        Include;MinimumInstallerVersion;InstallerVersionLessThan;Packages;Emu68VersionType;PoseidonVersion
        TRUE;2.2;9.9;UsbTool;WIP, WIP (Interpreter);4.x
        """;

    private static IEnumerable<string> InScope(PackageContext context) =>
        PackageCatalog.Selectable(InputDataSheet.Parse(Small, new Version(2, 3)), context).Where(p => p.InScope).Select(p => p.Name);

    [Fact]
    public void Network_packages_are_offered_only_for_a_stack_that_installs_them()
    {
        Assert.Equal(["Plain"], InScope(new("3.2.3", "Release", "", false, "")));
        Assert.Equal(["NetTool", "Plain"], InScope(new("3.2.3", "Release", "Roadshow - Demo", false, "")));
        Assert.Equal(["Plain"], InScope(new("3.2.3", "Release", "Miami - Demo", false, "")));
        Assert.Equal(["Plain"], InScope(new("3.2.3", "Nightly", "Roadshow - Demo", false, "")));
    }

    [Fact]
    public void Usb_packages_need_usb_on_and_a_matching_poseidon_and_emu68_version()
    {
        Assert.Equal(["Plain"], InScope(new("3.2.3", "WIP", "", false, "4.x")));
        Assert.Equal(["Plain", "UsbTool"], InScope(new("3.2.3", "WIP (Interpreter)", "", true, "4.x")));
        Assert.Equal(["Plain"], InScope(new("3.2.3", "WIP", "", true, "6.x")));
        Assert.Equal(["Plain"], InScope(new("3.2.3", "Release", "", true, "4.x")));
    }
}
