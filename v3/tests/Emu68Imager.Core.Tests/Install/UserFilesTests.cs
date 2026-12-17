// Finding the user's own Roadshow, Picasso96 and Miami files, and listing the local sources.
using System.Text;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Tests.Archives;

namespace Emu68Imager.Core.Tests.Install;

public sealed class UserFilesTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private string Put(string name, byte[] bytes)
    {
        var path = Path.Combine(_dir.FullName, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static byte[] Lha(params string[] names) =>
        TestArchives.Lha(names.Select(n => (n, Encoding.ASCII.GetBytes(n))).ToArray());

    private static readonly InputDataSheet Sheet = InputDataSheet.Parse(string.Join('\n',
        "#START_PackagestoInstall",
        "KickstartVersion;Language;PackageName;SourceType;SourcePath",
        @"3.2,3.2.3;;Picasso96 - Full;UserFiles - Local - Archive;Picasso96Install\Libs\rtg.library",
        @"3.2,3.2.3;;Picasso96 - Full;UserFiles - Local - Archive;Picasso96Install\Libs\Picasso96API.library",
        @"3.2,3.2.3;German;Picasso96 - Full;UserFiles - Local - Archive;Picasso96Install\Locale\German.catalog",
        "#START_PackageSources",
        "PackageName;SourceType;SourceLocation",
        "Miami - Full;UserFiles - Local - Files;",
        "Roadshow - Common;Local - Archive;Roadshow-Demo.lha",
        "Roadshow - Full;UserFiles - Local - Archive;",
        "Picasso96 - Full;UserFiles - Local - Archive;",
        "Other;Web - Aminet;Other.lha"), new Version(2, 3));

    [Fact]
    public void Roadshow_is_the_full_archive_by_name_and_contents()
    {
        Put("Roadshow-1.14.lha", Lha("Roadshow-Demo/Workbench/Libs/bsdsocket.library"));
        Put("Other.lha", Lha("Roadshow/Workbench/Libs/020/bsdsocket.library"));
        Assert.Null(UserFiles.FindRoadshow(_dir.FullName));

        var full = Put(Path.Combine("sub", "roadshow-1.15.LHA"), Lha("Roadshow-1.15/Workbench/Libs/020/bsdsocket.library"));
        Assert.Equal(full, UserFiles.FindRoadshow(_dir.FullName));
    }

    private static FileChoices For(string version, params string[] languages) =>
        new(version, ["English", .. languages], "Standard");

    [Fact]
    public void Picasso96_needs_every_file_of_the_full_version()
    {
        Put("Picasso96-old.lha", Lha("Picasso96Install/Libs/rtg.library"));
        Assert.Null(UserFiles.FindPicasso96(_dir.FullName, Sheet, For("3.2.3")));

        var full = Put("MyPicasso.lha", Lha("Picasso96Install/Libs/rtg.library", "Picasso96Install/Libs/Picasso96API.library"));
        Assert.Equal(full, UserFiles.FindPicasso96(_dir.FullName, Sheet, For("3.2.3")));
        // A chosen language's files are wanted too, and 3.1 has no full Picasso96.
        Assert.Null(UserFiles.FindPicasso96(_dir.FullName, Sheet, For("3.2.3", "German")));
        Assert.Null(UserFiles.FindPicasso96(_dir.FullName, Sheet, For("3.1")));
    }

    [Fact]
    public void Miami_needs_all_three_keys_of_the_right_sizes_in_one_folder()
    {
        Put(Path.Combine("a", "MIAMI.KEY1"), new byte[2048]);
        Put(Path.Combine("a", "MIAMI.KEY2"), new byte[2048]);
        Put(Path.Combine("b", "MIAMIDX.KEY"), new byte[4096]);
        Assert.Null(UserFiles.FindMiami(_dir.FullName));

        Put(Path.Combine("a", "miamidx.key"), new byte[4096]);
        Assert.Equal(Path.Combine(_dir.FullName, "a"), UserFiles.FindMiami(_dir.FullName));
    }

    [Fact]
    public void A_folder_that_isnt_there_has_nothing_in_it()
    {
        var missing = Path.Combine(_dir.FullName, "no");

        Assert.Null(UserFiles.FindRoadshow(missing));
        Assert.Null(UserFiles.FindPicasso96(missing, Sheet, For("3.2.3")));
        Assert.Null(UserFiles.FindMiami(missing));
    }

    [Fact]
    public void Local_sources_are_listed_for_selected_packages_in_table_order()
    {
        var sources = UserFiles.LocalSources(Sheet, ["Roadshow - Full", "Roadshow - Common", "Picasso96 - Full", "Other"],
            "shipped", new Dictionary<string, string> { ["Roadshow - Full"] = "mine.lha", ["Miami - Full"] = "keys" });

        Assert.Equal(
            [new LocalSource("Roadshow - Common", Path.Combine("shipped", "Roadshow-Demo.lha")), new LocalSource("Roadshow - Full", "mine.lha")],
            sources);
    }
}
