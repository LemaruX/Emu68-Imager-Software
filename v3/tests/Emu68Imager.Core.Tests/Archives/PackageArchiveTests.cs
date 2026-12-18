// Reading files out of package archives. That the copied readers give the same names and bytes as
// the current imager was checked on every package archive in the input data (see AGENTS.md); these
// tests check v3's own part, which runs on Linux in the GitHub build too.
using System.Text;
using Emu68Imager.Core.Archives;

namespace Emu68Imager.Core.Tests.Archives;

public sealed class PackageArchiveTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private static readonly byte[] Content = Encoding.ASCII.GetBytes("Amiga file contents");

    private string Lha(string name)
    {
        var path = Path.Combine(_dir.FullName, "test.lha");
        File.WriteAllBytes(path, TestArchives.Lha((name, Content)));
        return path;
    }

    private string Zip(string name)
    {
        var path = Path.Combine(_dir.FullName, "test.zip");
        TestArchives.Zip(path, (name, Content));
        return path;
    }

    [Theory]
    [InlineData(@"Tool\Docs\ReadMe")]
    [InlineData("Tool/Docs/ReadMe")]
    public void A_file_in_a_folder_of_a_lha_is_found_by_the_input_datas_path(string nameInArchive)
    {
        using var archive = PackageArchive.Open(Lha(nameInArchive));

        Assert.Equal(Content, archive.Read(@"Tool\Docs\ReadMe"));
        Assert.Equal([nameInArchive.Replace('/', '\\')], archive.NamesForWildcards);
    }

    // On Linux and macOS the reader's own lookup compares the path with a cleaned name ("espa_ol") or a
    // name that still has "\\"; a Linux test of the Directory Opus package failed on exactly this.
    [Theory]
    [InlineData("DOpus\\catalogs\\espa\u00f1ol\\DOpus4_Config.catalog")]
    [InlineData("DOpus/catalogs/espa\u00f1ol/DOpus4_Config.catalog")]
    public void A_file_with_an_accented_letter_in_its_folder_is_found_by_the_input_datas_path(string nameInArchive)
    {
        using var archive = PackageArchive.Open(Lha(nameInArchive));

        Assert.Equal(Content, archive.Read("DOpus\\catalogs\\espa\u00f1ol\\DOpus4_Config.catalog"));
    }

    [Fact]
    public void A_file_in_a_folder_of_a_zip_is_found_by_the_input_datas_path()
    {
        using var archive = PackageArchive.Open(Zip("Tool/Docs/ReadMe"));

        Assert.Equal(Content, archive.Read(@"Tool\Docs\ReadMe"));
        Assert.Equal([@"Tool\Docs\ReadMe"], archive.NamesForWildcards);
    }

    [Fact]
    public void Accented_letters_in_lha_names_become_underscores_as_in_the_current_imager()
    {
        using var archive = PackageArchive.Open(Lha("Tool/Läs mig"));

        Assert.Equal(Content, archive.Read(@"Tool\L_s mig"));
    }

    [Fact]
    public void A_missing_file_says_which()
    {
        using var archive = PackageArchive.Open(Zip("Tool/ReadMe"));

        var error = Assert.Throws<FileNotFoundException>(() => archive.Read(@"Tool\Other"));
        Assert.Equal(@"Tool\Other isn't in the archive.", error.Message);
    }

    [Fact]
    public void Other_kinds_of_file_are_refused()
    {
        var path = Path.Combine(_dir.FullName, "test.gz");
        File.WriteAllBytes(path, [1, 2, 3]);

        Assert.Throws<NotSupportedException>(() => PackageArchive.Open(path));
    }
}
