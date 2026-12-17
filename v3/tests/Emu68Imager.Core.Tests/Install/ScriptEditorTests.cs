// Changing the Amiga scripts. That ScriptEditor writes the same scripts as the current imager's
// Write-UpdatedAmigaScripts (apart from the differences in its header) was checked with real
// install media (see AGENTS.md); these tests use scripts and a SupportingFiles.zip made here.
using System.Text;
using Emu68Imager.Core.Archives;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Tests.Archives;

namespace Emu68Imager.Core.Tests.Install;

public sealed class ScriptEditorTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    private readonly InterimDrives _drives;
    private readonly string _supporting;

    public ScriptEditorTests()
    {
        _drives = new InterimDrives(Path.Combine(_dir.FullName, "drives"));
        _supporting = Path.Combine(_dir.FullName, "SupportingFiles.zip");
        TestArchives.Zip(_supporting,
            ("AmigaFiles/System/S/Startup-Sequence_A", Encoding.UTF8.GetBytes("A1\nA2\n")),
            ("AmigaFiles/System/S/Startup-Sequence_B", Encoding.UTF8.GetBytes("B1")),
            ("AmigaFiles/System/S/User-Startup_C", Encoding.UTF8.GetBytes("C1\n")),
            ("AmigaFiles/System/WBStartup/Rexx_1", Encoding.UTF8.GetBytes("say 'hi'")),
            ("AmigaFiles/System/S/OneTimeRun/Ibrowse", Encoding.UTF8.GetBytes("spatch [PATH]codecs/gif.codec\n")));
    }

    public void Dispose() => _dir.Delete(recursive: true);

    private static ScriptChange Change(string script, string action, string start = "", string end = "", string file = "",
        string order = "3", bool arexx = false) => new(order, script, action, start, end, file, arexx);

    private static ScriptToChange Kept(string script, string text) => new(script, "", Encoding.Latin1.GetBytes(text));

    private string Write(IReadOnlyList<ScriptChange> changes, params ScriptToChange[] kept) => Write(changes, [], kept);

    private string Write(IReadOnlyList<ScriptChange> changes, IReadOnlyList<PathScript> pathScripts, params ScriptToChange[] kept)
    {
        using var zip = PackageArchive.Open(_supporting);
        ScriptEditor.Write(changes, pathScripts, kept, zip, _drives, "2.3");
        var script = changes.Count > 0 ? changes[0].Script : pathScripts[0].DestinationPath;
        return Encoding.Latin1.GetString(File.ReadAllBytes(_drives.PathOf("System", script)));
    }

    [Fact]
    public void Lines_go_before_and_after_every_matching_line_ignoring_case()
    {
        var text = Write(
            [Change(@"S\Startup-Sequence", "InjectBefore", "binddrivers", file: @"S\Startup-Sequence_B"),
             Change(@"S\Startup-Sequence", "InjectAfter", "SetPatch", file: @"S\Startup-Sequence_B")],
            Kept(@"S\Startup-Sequence", "SetPatch\nBindDrivers\nLoadWB\n"));

        Assert.Equal(
            "SetPatch\n;Lines added by Emu68 Imager v2.3 - BEGIN\nB1\n;Lines added by Emu68 Imager v2.3 - END\n" +
            ";Lines added by Emu68 Imager v2.3 - BEGIN\nB1\n;Lines added by Emu68 Imager v2.3 - END\nBindDrivers\nLoadWB\n", text);
    }

    [Fact]
    public void Rows_with_the_same_point_become_one_block_in_install_order()
    {
        var text = Write(
            [Change(@"S\Startup-Sequence", "InjectBefore", "LoadWB", file: @"S\Startup-Sequence_B", order: "3"),
             Change(@"S\Startup-Sequence", "InjectBefore", "LoadWB", file: @"S\Startup-Sequence_A", order: "1")],
            Kept(@"S\Startup-Sequence", "LoadWB"));

        Assert.Equal(";Lines added by Emu68 Imager v2.3 - BEGIN\nA1\nA2\n\nB1\n;Lines added by Emu68 Imager v2.3 - END\nLoadWB", text);
    }

    [Fact]
    public void Remove_takes_out_the_section_and_leaves_a_comment()
    {
        var text = Write(
            [Change(@"S\Startup-Sequence", "Remove", "- CPU Section -", "- End of CPU Section -")],
            Kept(@"S\Startup-Sequence", "SetPatch\n; - CPU Section -\nCPU x\n; - End of CPU Section -\nLoadWB"));

        Assert.Equal("SetPatch\n; Lines removed by Emu68 Imager v2.3\nLoadWB", text);
    }

    [Fact]
    public void A_new_script_gets_a_header_and_added_lines_go_at_the_end()
    {
        var text = Write([Change(@"S\User-Startup", "Add", file: @"S\User-Startup_C")]);

        Assert.Equal(";Script created by Emu68 Imager v2.3\n;Lines added by Emu68 Imager v2.3 - BEGIN\nC1\n\n" +
                     ";Lines added by Emu68 Imager v2.3 - END", text);
    }

    [Fact]
    public void Arexx_blocks_get_arexx_comments()
    {
        var text = Write([Change(@"WBStartup\MenuTools", "InjectAfter", "ADDRESS WORKBENCH", file: @"WBStartup\Rexx_1", arexx: true)],
            Kept(@"WBStartup\MenuTools", "/* x */\nADDRESS WORKBENCH\nEXIT"));

        Assert.Equal("/* x */\nADDRESS WORKBENCH\n/*\nLines added by Emu68 Imager v2.3 - BEGIN\n*/\nsay 'hi'\n" +
                     "/*\nLines added by Emu68 Imager v2.3 - END\n*/\nEXIT", text);
    }

    [Fact]
    public void Kept_scripts_keep_their_latin1_characters_and_lose_carriage_returns()
    {
        var text = Write([Change(@"S\Startup-Sequence", "Add", file: @"S\Startup-Sequence_B")],
            Kept(@"s\startup-sequence", "; \u00a9 Cloanto\r\nLoadWB"));

        Assert.StartsWith("; \u00a9 Cloanto\nLoadWB\n", text);
    }

    [Theory]
    [InlineData("System", @"Programs\IBrowse", "spatch SYS:Programs/IBrowse/codecs/gif.codec\n")]
    [InlineData("Work", @"Net\IBrowse\", "spatch Work:Net/IBrowse/codecs/gif.codec\n")]
    [InlineData("Work", "", "spatch Work:codecs/gif.codec\n")]
    public void Path_scripts_get_the_package_folder(string drive, string path, string expected)
    {
        var text = Write([], [new PathScript("Local - Files", @"System\S\OneTimeRun\Ibrowse", @"S\OneTimeRun\Ibrowse", drive, path)]);

        Assert.Equal(expected, text);
    }

    [Fact]
    public void Path_scripts_use_where_the_package_was_put_or_else_its_usual_place()
    {
        var sheet = InputDataSheet.Parse("""
            #START_Packages
            Include;MinimumInstallerVersion;InstallerVersionLessThan;KickstartVersion;PackageName;PackageDefaultDrive;PackageDefaultPath
            TRUE;2.2;9.9;3.1;Ibrowse;System;Programs\IBrowse
            TRUE;2.2;9.9;3.1;Other;System;Programs\Other
            #START_FileContentsModifyPath
            Include;MinimumInstallerVersion;InstallerVersionLessThan;KickstartVersion;PackageName;RevisedDrive;RevisedPath;SourceType;SourcePath;DestinationPath
            TRUE;2.2;9.9;3.1,3.2;Ibrowse;;;Local - Files;System\S\OneTimeRun\Ibrowse;S\OneTimeRun\Ibrowse
            TRUE;2.2;9.9;3.1;Other;;;Local - Files;System\S\OneTimeRun\Other;S\OneTimeRun\Other
            TRUE;2.2;9.9;3.1;Unticked;;;Local - Files;System\S\OneTimeRun\Unticked;S\OneTimeRun\Unticked
            """, new Version(2, 3));

        var scripts = PackageFiles.PathScripts(sheet, ["Ibrowse", "Other"], "3.1",
            [new PackageLocation("Ibrowse", "System", @"Programs\IBrowse", "Work", @"Net\IBrowse")]);

        Assert.Equal(
            [new PathScript("Local - Files", @"System\S\OneTimeRun\Ibrowse", @"S\OneTimeRun\Ibrowse", "Work", @"Net\IBrowse"),
             new PathScript("Local - Files", @"System\S\OneTimeRun\Other", @"S\OneTimeRun\Other", "System", @"Programs\Other")],
            scripts);
    }
}
