// Finding the user's install media. InstallMediaFinder gave the same results as the current
// imager's Get-OSSources, Compare-ADFHashes and Compare-CDHashes on real media for six setups
// (Get-InstallMediaResults.ps1, see AGENTS.md); these tests use made-up disks and a small sheet.
using System.Security.Cryptography;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;

namespace Emu68Imager.Core.Tests.Install;

public sealed class InstallMediaFinderTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private static readonly FileChoices Ws31 = new("3.1", ["English"], "Standard");

    // An ADF-sized file filled with one byte, and its MD5.
    private string Adf(string name, byte fill)
    {
        var path = Path.Combine(_dir.FullName, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Enumerable.Repeat(fill, (int)InstallMediaFinder.AdfSize).ToArray());
        return path;
    }

    private static string Md5(byte fill) =>
        Convert.ToHexString(MD5.HashData(Enumerable.Repeat(fill, (int)InstallMediaFinder.AdfSize).ToArray()));

    private static InputDataSheet Sheet() => InputDataSheet.Parse($"""
        #START_OSSources
        Include;KickstartVersion;PackageName;IconSet;Language;SourceType;SourceLocation;ArchiveinArchiveName;ArchiveinArchivePassword
        TRUE;3.1;OS Install;;;ADF;Workbench3_1;;
        TRUE;3.1;OS Install;;;ADF;Workbench3_1;;
        TRUE;3.1;OS Install;;German;ADF;LocaleDE3_1;;
        TRUE;3.2;OS Install;;;ADF;Workbench3_2;;
        TRUE;3.1;OS Install;;;ADF;Locale3_1;;
        #START_DiskIcons
        Include;KickstartVersion;IconSet;DiskType;IconType;IconSource;InstallMedia
        TRUE;3.1;Standard;Amiga;RamDisk;Storage3_1;ADF
        TRUE;3.1;Standard;Amiga;System;Install3_1;ADF
        TRUE;3.1;GlowIcons;Amiga;System;Glow3_1;ADF
        TRUE;3.1;Standard;GPT;Data;GptOnly3_1;ADF
        #START_InstallMediaHashes
        Include;Sequence;WorkbenchVersion;TypeofCheck;Hash;InstallMedia;ADF_Name;FriendlyName;ADFSource
        TRUE;2;3.1;Hash;{Md5(1)};Disk;Workbench3_1;Workbench 3.1;Commodore
        TRUE;1;3.1;Hash;{Md5(2)};Disk;Workbench3_1;Workbench 3.1;Cloanto
        TRUE;1;3.1;Hash;{Md5(3)};Disk;Install3_1;Install 3.1;Cloanto
        TRUE;1;3.1;Hash;{Md5(4)};Disk;Locale3_1;Locale 3.1;Cloanto
        TRUE;1;3.9;Hash;{Md5(5)};Archive;BoingBag1;Boing Bag 1;Haage
        TRUE;1;3.9;Hash;{Md5(6)};Archive;BoingBag2;Boing Bag 2;Haage
        """, new Version(2, 3));

    [Fact]
    public void Needed_media_come_from_the_os_sources_and_the_disk_icons_for_the_choices()
    {
        var needed = InstallMediaFinder.Needed(Sheet(), Ws31, "MBR");

        // Workbench3_1 once; no German locale, no 3.2, no RamDisk icon source, no GlowIcons, no GPT-only icon.
        Assert.Equal(["Workbench3_1", "Locale3_1", "Install3_1"], needed.Select(n => n.Name));
        Assert.Equal("Workbench 3.1", needed[0].FriendlyName);
    }

    [Fact]
    public void Icons_for_the_disk_type_and_chosen_languages_are_included()
    {
        var needed = InstallMediaFinder.Needed(Sheet(), Ws31 with { Languages = ["English", "German"] }, "GPT");

        Assert.Contains(needed, n => n.Name == "LocaleDE3_1");
        Assert.Contains(needed, n => n.Name == "GptOnly3_1");
    }

    [Fact]
    public void An_adf_is_recognised_by_its_hash_and_the_lowest_sequence_wins()
    {
        Adf(Path.Combine("a", "commodore.adf"), 1);
        var cloanto = Adf(Path.Combine("b", "cloanto.adf"), 2);
        Adf(@"install.adf", 3);
        File.WriteAllBytes(Path.Combine(_dir.FullName, "not-an-adf.bin"), [4]);   // wrong size: not checked

        var found = InstallMediaFinder.FindAdfs(Sheet(), InstallMediaFinder.Needed(Sheet(), Ws31, "MBR"), _dir.FullName);

        var workbench = found.Single(f => f.Name == "Workbench3_1");
        Assert.Equal(cloanto, workbench.Path);
        Assert.Equal("Cloanto", workbench.Source);
        Assert.Equal("Disk", workbench.InstallMedia);
        Assert.True(found.Single(f => f.Name == "Install3_1").IsFound);
    }

    [Fact]
    public void Missing_adfs_are_listed()
    {
        Adf("wb.adf", 2);

        var found = InstallMediaFinder.FindAdfs(Sheet(), InstallMediaFinder.Needed(Sheet(), Ws31, "MBR"), _dir.FullName);

        Assert.Equal(["Locale3_1", "Install3_1"], found.Where(f => !f.IsFound).Select(f => f.Name));
        Assert.Equal("Install 3.1", found.Single(f => f.Name == "Install3_1").FriendlyName);
    }

    [Fact]
    public void Missing_cd_media_are_listed_unlike_the_current_imager()
    {
        File.WriteAllBytes(Path.Combine(_dir.FullName, "bb1.lha"), Enumerable.Repeat((byte)5, (int)InstallMediaFinder.AdfSize).ToArray());
        InstallMediaNeeded[] needed = [new("BoingBag1", "Archive", "Boing Bag 1", "", ""), new("BoingBag2", "Archive", "Boing Bag 2", "", "")];

        var found = InstallMediaFinder.FindCdMedia(Sheet(), needed, "3.9", _dir.FullName);

        Assert.True(found.Single(f => f.Name == "BoingBag1").IsFound);
        Assert.False(found.Single(f => f.Name == "BoingBag2").IsFound);
    }

    [Fact]
    public void A_folder_that_doesnt_exist_finds_nothing()
    {
        var found = InstallMediaFinder.FindAdfs(Sheet(), InstallMediaFinder.Needed(Sheet(), Ws31, "MBR"),
            Path.Combine(_dir.FullName, "nowhere"));

        Assert.All(found, f => Assert.False(f.IsFound));
    }
}
