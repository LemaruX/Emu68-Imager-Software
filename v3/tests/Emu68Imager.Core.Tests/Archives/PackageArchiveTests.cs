// Reading files out of package archives. That the copied readers give the same names and bytes as
// the current imager was checked on every package archive in the input data (see AGENTS.md); these
// tests check v3's own part, which runs on Linux in the GitHub build too.
using System.IO.Compression;
using System.Text;
using Emu68Imager.Core.Archives;

namespace Emu68Imager.Core.Tests.Archives;

public sealed class PackageArchiveTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private static readonly byte[] Content = Encoding.ASCII.GetBytes("Amiga file contents");

    // A .lha with one stored (-lh0-) file, level 0 header, as old MS-DOS and Amiga LHA write.
    private string Lha(string name)
    {
        var nameBytes = Encoding.Latin1.GetBytes(name);
        var header = new List<byte>();
        header.AddRange(Encoding.ASCII.GetBytes("-lh0-"));
        header.AddRange(BitConverter.GetBytes((uint)Content.Length));   // packed size
        header.AddRange(BitConverter.GetBytes((uint)Content.Length));   // original size
        header.AddRange(BitConverter.GetBytes(0x5A210000u));            // DOS date and time
        header.Add(0x20);                                               // attributes
        header.Add(0);                                                  // header level
        header.Add((byte)nameBytes.Length);
        header.AddRange(nameBytes);
        header.AddRange(BitConverter.GetBytes(Crc16(Content)));

        var file = new List<byte> { (byte)header.Count, (byte)header.Sum(b => b) };
        file.AddRange(header);
        file.AddRange(Content);
        file.Add(0);
        var path = Path.Combine(_dir.FullName, "test.lha");
        File.WriteAllBytes(path, [.. file]);
        return path;
    }

    private static ushort Crc16(byte[] data)
    {
        ushort crc = 0;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
                crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1);
        }
        return crc;
    }

    private string Zip(string name)
    {
        var path = Path.Combine(_dir.FullName, "test.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        using (var stream = zip.CreateEntry(name).Open())
            stream.Write(Content);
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
