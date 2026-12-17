// Putting Workbench on the drives. That OsInstaller writes the same files as the current imager's
// Write-OSInstallLines was checked with real install media (see AGENTS.md); ADFs and the OS 3.9 CD
// are the user's own, so these tests use an archive made here (the Boing Bag kind of medium), and
// run in the GitHub build too.
using System.Text;
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Tests.Archives;

namespace Emu68Imager.Core.Tests.Install;

public sealed class OsInstallerTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    private readonly InterimDrives _drives;

    public OsInstallerTests() => _drives = new InterimDrives(Path.Combine(_dir.FullName, "drives"));

    public void Dispose() => _dir.Delete(recursive: true);

    private static byte[] Bytes(string text) => Encoding.ASCII.GetBytes(text);

    private static OsFile Row(string sourcePath, string destination, string protection = "", bool defaultIcon = false,
        bool script = false, bool modifyIcon = false, string prefs = "") =>
        new("BoingBag", sourcePath, "System", destination, false, protection, defaultIcon, script, modifyIcon, prefs);

    // A Boing Bag: an .lha holding a zip ("AmigaOS-Update") with the update's files.
    private Dictionary<string, MediumToUse> BoingBag(params (string Name, byte[] Data)[] files)
    {
        var zip = Path.Combine(_dir.FullName, "inner.zip");
        TestArchives.Zip(zip, files.Where(f => f.Name.StartsWith("AiA/")).Select(f => (f.Name[4..], f.Data)).ToArray());
        var lha = Path.Combine(_dir.FullName, "BoingBag.lha");
        File.WriteAllBytes(lha, TestArchives.Lha([.. files.Where(f => !f.Name.StartsWith("AiA/")), ("AmigaOS-Update", File.ReadAllBytes(zip))]));
        return new() { ["BoingBag"] = new MediumToUse(lha, "Archive", "AmigaOS-Update", "") };
    }

    private byte[] Written(string path) => File.ReadAllBytes(_drives.PathOf("System", path));

    [Fact]
    public void Files_come_from_the_archive_and_from_the_zip_inside_it()
    {
        var media = BoingBag(("Readme", Bytes("readme")), ("AiA/Libs/new.library", Bytes("library")));

        OsInstaller.Install([Row("Readme", @"Docs\Readme"), Row(@"AiA\Libs\new.library", @"Libs\new.library")], media, _drives, true);

        Assert.Equal("readme", Encoding.ASCII.GetString(Written(@"Docs\Readme")));
        Assert.Equal("library", Encoding.ASCII.GetString(Written(@"Libs\new.library")));
    }

    [Fact]
    public void Protection_bits_go_in_the_folders_UAEFSDB_file()
    {
        var media = BoingBag(("AiA/C/Tool", Bytes("tool")), ("AiA/C/Other", Bytes("other")));

        OsInstaller.Install([Row(@"AiA\C\Tool", @"C\Tool", "SRE"), Row(@"AiA\C\Other", @"C\Other", "rwed")], media, _drives, true);

        var database = Written(@"C\_UAEFSDB.___");
        Assert.Equal(1200, database.Length);
        // "SRE": S set; W and D missing, so their bits are set (0x04 | 0x01).
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0x45 }, database[..5]);
        Assert.Equal("Tool", Encoding.ASCII.GetString(database, 5, 4));
        Assert.Equal(0, database[9]);
        Assert.Equal("Tool", Encoding.ASCII.GetString(database, 262, 4));
        Assert.Equal(0x00, database[604]);   // "rwed", in lower case, sets none
        Assert.Equal("Other", Encoding.ASCII.GetString(database, 605, 5));
    }

    [Fact]
    public void Setting_protection_again_replaces_the_files_record()
    {
        var file = _drives.PathOf("System", @"S\Startup-Sequence");

        _drives.SetProtection(file, "RWED");
        _drives.SetProtection(_drives.PathOf("System", @"S\startup-sequence"), "SRWED");

        var database = Written(@"S\_UAEFSDB.___");
        Assert.Equal(600, database.Length);
        Assert.Equal(0x40, database[4]);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void WBConfig_prefs_gets_the_backdrop_setting_at_byte_51(bool backdrop, byte expected)
    {
        var prefs = Enumerable.Repeat((byte)7, 60).ToArray();
        var media = BoingBag(("AiA/Prefs/Env-Archive/Sys/WBConfig.prefs", prefs));

        OsInstaller.Install([Row(@"AiA\Prefs\Env-Archive\Sys\WBConfig.prefs", @"Prefs\Env-Archive\Sys\WBConfig.prefs", prefs: "WBPrefs")],
            media, _drives, backdrop);

        var written = Written(@"Prefs\Env-Archive\Sys\WBConfig.prefs");
        Assert.Equal(expected, written[51]);
        Assert.Equal(prefs.Where((_, i) => i != 51), written.Where((_, i) => i != 51));
    }

    [Fact]
    public void Default_icons_icons_to_change_and_scripts_are_kept_for_later()
    {
        var media = BoingBag(("AiA/Disk.info", Bytes("disk")), ("AiA/Prefs.info", Bytes("prefs")), ("AiA/S/Startup-Sequence", Bytes("script")),
            ("AiA/Def.info", Bytes("def")));

        var result = OsInstaller.Install([
            Row(@"AiA\Disk.info", "", defaultIcon: true),
            Row(@"AiA\Def.info", @"Def.info", defaultIcon: true),
            Row(@"AiA\Prefs.info", @"Prefs.info", modifyIcon: true),
            Row(@"AiA\S\Startup-Sequence", @"S\Startup-Sequence", script: true)], media, _drives, true);

        Assert.Equal([@"AiA\Disk.info", @"AiA\Def.info"], result.DefaultIcons.Select(i => i.SourcePath));
        Assert.Equal("disk", Encoding.ASCII.GetString(result.DefaultIcons[0].Icon));
        // A default icon is also written if it has a destination; the other two are written later.
        Assert.Equal([_drives.PathOf("System", "Def.info")], _drives.Files);
        Assert.Equal(_drives.PathOf("System", "Prefs.info"), Assert.Single(result.IconsToChange).DestinationPath);
        var script = Assert.Single(result.Scripts);
        Assert.Equal(@"S\Startup-Sequence", script.ScriptSource);
        Assert.Equal("script", Encoding.ASCII.GetString(script.Bytes));
    }

    [Fact]
    public void A_missing_file_or_medium_stops_with_its_name()
    {
        var media = BoingBag(("Readme", Bytes("readme")));

        var file = Assert.Throws<FileNotFoundException>(() => OsInstaller.Install([Row("Missing", "Missing")], media, _drives, true));
        Assert.Contains("Missing", file.Message);
        var medium = Assert.Throws<FileNotFoundException>(() =>
            OsInstaller.Install([Row("Readme", "Readme") with { SourceLocation = "Workbench3_1" }], media, _drives, true));
        Assert.Contains("Workbench3_1", medium.Message);
    }
}
