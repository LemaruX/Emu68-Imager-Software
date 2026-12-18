// Putting package files on the drives. That PackageInstaller writes the same files as the current
// imager's Write-PackageInstallLines was checked on the real downloads (see AGENTS.md); these tests
// cover each kind of row with small archives made here, so they run in the GitHub build too.
using System.Text;
using Emu68Imager.Core.Boot;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Tests.Archives;

namespace Emu68Imager.Core.Tests.Install;

public sealed class PackageInstallerTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    private readonly InterimDrives _drives;
    private readonly List<IconToChange> _icons = [];

    public PackageInstallerTests()
    {
        Directory.CreateDirectory(Downloads);
        _drives = new InterimDrives(Path.Combine(_dir.FullName, "drives"));
    }

    public void Dispose() => _dir.Delete(recursive: true);

    private string Downloads => Path.Combine(_dir.FullName, "downloads");

    private static byte[] Bytes(string text) => Encoding.ASCII.GetBytes(text);

    private static PackageFile Row(string source, string sourcePath, string destination, string type = "Web - Github",
        string archiveInArchive = "", bool modifyIcon = false, string package = "Tool") =>
        new(package, type, source, sourcePath, archiveInArchive, "System", destination, modifyIcon);

    private static readonly BootFileChoices NoBootFiles = new(new BootSettings(), false, true, "", "", []);

    private void Install(BootFileChoices boot, params PackageFile[] rows)
    {
        var downloads = rows.Select(r => r.SourceLocation).Distinct().ToList();
        foreach (var source in PackageInstaller.Sources(rows, Downloads, downloads, []))
            PackageInstaller.Install(source, _drives, boot, _icons);
    }

    private void Install(params PackageFile[] rows) => Install(NoBootFiles, rows);

    private string Written(string path) => File.ReadAllText(_drives.PathOf("System", path));

    private bool Exists(string path) => File.Exists(_drives.PathOf("System", path));

    [Fact]
    public void A_star_at_the_end_of_both_paths_puts_every_match_in_the_folder_under_its_own_name()
    {
        File.WriteAllBytes(Path.Combine(Downloads, "AmiSSL.lha"), TestArchives.Lha(
            ("AmiSSL/Certs/a.pem", Bytes("a")), ("AmiSSL/Certs/More/b.pem", Bytes("b")), ("AmiSSL/Doc/ReadMe", Bytes("doc"))));

        Install(Row("AmiSSL.lha", @"AmiSSL\Certs\*", @"Programs\AMISSL\Certs\*"));

        // "*" matches across folders too, and every match lands in the one folder.
        Assert.Equal("a", Written(@"Programs\AMISSL\Certs\a.pem"));
        Assert.Equal("b", Written(@"Programs\AMISSL\Certs\b.pem"));
        Assert.Equal(2, _drives.Files.Count);
    }

    [Fact]
    public void A_star_only_in_the_source_matches_ignoring_case_and_goes_to_the_named_file()
    {
        TestArchives.Zip(Path.Combine(Downloads, "Kit.zip"), ("KIT-1.2/Kit", Bytes("kit")), ("KIT-1.2/Other", Bytes("x")));

        Install(Row("Kit.zip", @"Kit-1.*\Kit", @"Programs\Kit\Kit"));

        Assert.Equal("kit", Written(@"Programs\Kit\Kit"));
        Assert.Single(_drives.Files);
    }

    [Fact]
    public void A_file_can_come_from_a_lha_inside_a_zip()
    {
        TestArchives.Zip(Path.Combine(Downloads, "Tools.zip"),
            ("Contrib/Info.lha", TestArchives.Lha(("Info/Info", Bytes("inner")))));

        Install(Row("Tools.zip", @"Info\Info", @"Programs\Info", archiveInArchive: @"Contrib\Info.lha"));

        Assert.Equal("inner", Written(@"Programs\Info"));
    }

    [Fact]
    public void A_download_that_isnt_an_archive_is_copied_as_it_is()
    {
        File.WriteAllBytes(Path.Combine(Downloads, "genet.device"), Bytes("driver"));
        File.WriteAllBytes(Path.Combine(Downloads, "Videocore.card"), Bytes("card"));

        Install(Row("genet.device", "genet.device", @"Devs\Networks\genet.device"),
                Row("Videocore.card", "Videocore.card", @"Libs\Picasso96\Videocore.card"));

        Assert.Equal("driver", Written(@"Devs\Networks\genet.device"));
        Assert.Equal("card", Written(@"Libs\Picasso96\Videocore.card"));
    }

    [Fact]
    public void An_icon_marked_to_be_changed_is_kept_for_later_instead_of_written()
    {
        TestArchives.Zip(Path.Combine(Downloads, "DOpus.zip"), ("DOpus/DirectoryOpus.info", Bytes("icon")));

        Install(Row("DOpus.zip", @"DOpus\DirectoryOpus.info", @"Programs\DOpus\DirectoryOpus.info", modifyIcon: true));

        var icon = Assert.Single(_icons);
        Assert.Equal(Bytes("icon"), icon.Icon);
        Assert.Equal(_drives.PathOf("System", @"Programs\DOpus\DirectoryOpus.info"), icon.DestinationPath);
        Assert.Empty(_drives.Files);
    }

    [Fact]
    public void Documentation_pages_get_unix_line_endings_and_pictures_are_copied()
    {
        TestArchives.Zip(Path.Combine(Downloads, "Docs.zip"), ("Docs/page.html", Bytes("<p>\r\n</p>\r\n")), ("Docs/a.png", Bytes("png")));

        Install(Row("Docs.zip", @"Docs\page.html", @"PiStorm\Docs\page.html", "Web - Github Emu68 Documentation"),
                Row("Docs.zip", @"Docs\a.png", @"PiStorm\Docs\a.png", "Web - Github Emu68 Documentation"));

        Assert.Equal("<p>\n</p>\n", Written(@"PiStorm\Docs\page.html"));
        Assert.Equal("png", Written(@"PiStorm\Docs\a.png"));
    }

    private static BootFileChoices Boot(bool busTest, bool release) => new(
        new BootSettings { InstallOsFiles = true, KickstartVersion = new Version(3, 2, 3) }, busTest, release, "kick.rom", "", []);

    [Theory]
    [InlineData(true, false, true)]     // 1.1 with the bus test: config.txt has it, config.txt.bak (put back after the first boot) hasn't
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]     // 1.0.7 never gets it in config.txt
    public void Config_txt_gets_the_bus_test_and_a_copy_without_it(bool busTest, bool release, bool expected)
    {
        TestArchives.Zip(Path.Combine(Downloads, "SupportingFiles.zip"), ("AmigaFiles/Emu68Boot/config11.txt", Bytes("[DTOVERLAY_DIAGNOSTIC]\n[ROMPATH]")));

        Install(Boot(busTest, release), Row("SupportingFiles.zip", @"AmigaFiles\Emu68Boot\config11.txt", "config.txt", "Local - Files - Config.txt"));

        Assert.Equal(expected, Written("config.txt").Contains("dtparam=buptest"));
        Assert.Contains("initramfs /kick.rom", Written("config.txt"));
        Assert.Equal(expected, Exists("config.txt.bak"));
        if (expected)
            Assert.DoesNotContain("buptest", Written("config.txt.bak"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cmdline_txt_gets_the_bus_test_the_same_way_round_as_config_txt(bool busTest)
    {
        TestArchives.Zip(Path.Combine(Downloads, "SupportingFiles.zip"), ("AmigaFiles/Emu68Boot/cmdline.txt", Bytes("[CMDLINE]")));

        Install(Boot(busTest, release: true), Row("SupportingFiles.zip", @"AmigaFiles\Emu68Boot\cmdline.txt", "cmdline.txt", "Local - Files - Cmdline.txt"));

        Assert.Equal(busTest, Written("cmdline.txt").Contains("buptest=512 bupiter=1"));
        Assert.Equal(busTest, Exists("cmdline.txt.bak"));
        if (busTest)
            Assert.DoesNotContain("buptest", Written("cmdline.txt.bak"));
    }

    [Fact]
    public void A_file_missing_from_its_archive_stops_with_its_name()
    {
        TestArchives.Zip(Path.Combine(Downloads, "Tool.zip"), ("Tool/A", Bytes("a")));

        var error = Assert.Throws<FileNotFoundException>(() => Install(Row("Tool.zip", @"Tool\B", @"C\B")));
        var size = new FileInfo(Path.Combine(Downloads, "Tool.zip")).Length;
        Assert.Equal($@"Tool\B for Tool isn't in Tool.zip ({size:N0} bytes).", error.Message);
    }

    [Fact]
    public void A_file_written_twice_ignoring_case_is_one_file_under_its_first_name()
    {
        TestArchives.Zip(Path.Combine(Downloads, "One.zip"), ("x/Lib", Bytes("one")));
        TestArchives.Zip(Path.Combine(Downloads, "Two.zip"), ("x/Lib", Bytes("two")));

        Install(Row("One.zip", @"x\Lib", @"Libs\my.library"), Row("Two.zip", @"x\Lib", @"LIBS\My.Library"));

        Assert.Equal([_drives.PathOf("System", @"Libs\my.library")], _drives.Overwritten);
        Assert.Equal(["Libs"], Directory.GetDirectories(_drives.PathOf("System", "")).Select(Path.GetFileName));
        Assert.Equal(["my.library"], Directory.GetFiles(_drives.PathOf("System", "Libs")).Select(Path.GetFileName));
        Assert.Equal("two", Written(@"Libs\my.library"));
    }

    [Fact]
    public void Local_files_come_from_the_users_copy_and_are_installed_after_the_downloads()
    {
        var local = Path.Combine(_dir.FullName, "Roadshow-1.15.lha");
        File.WriteAllBytes(local, TestArchives.Lha(("Roadshow/bsdsocket.library", Bytes("full"))));
        TestArchives.Zip(Path.Combine(Downloads, "Web.zip"), ("x/bsdsocket.library", Bytes("web")));
        PackageFile[] rows =
        [
            Row("", @"Roadshow\bsdsocket.library", @"Libs\bsdsocket.library", "UserFiles - Local - Archive", package: "Roadshow - Full"),
            Row("Web.zip", @"x\bsdsocket.library", @"Libs\bsdsocket.library"),
            Row("NotDownloaded.zip", @"y\z", @"C\z"),   // not in the download list: not installed
        ];

        var sources = PackageInstaller.Sources(rows, Downloads, ["Web.zip"], [new LocalSource("Roadshow - Full", local)]);

        Assert.Equal([Path.Combine(Downloads, "Web.zip"), local], sources.Select(s => s.Path));
        foreach (var source in sources)
            PackageInstaller.Install(source, _drives, NoBootFiles, _icons);
        Assert.Equal("full", Written(@"Libs\bsdsocket.library"));
    }
}
