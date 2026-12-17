using System.Security.Cryptography;
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.InputData;
using Xunit;

namespace Emu68Imager.Core.Tests.Disk;

public sealed class AmigaFileSystemsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("emu68-fs").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Put(string name, string content)
    {
        var path = Path.GetFullPath(Path.Combine(_root, name));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private static string Md5(string content) => Convert.ToHexString(MD5.HashData(System.Text.Encoding.UTF8.GetBytes(content)));

    [Fact]
    public void Files_are_picked_by_their_hash_and_the_users_folder_wins()
    {
        var sheet = InputDataSheet.Parse(
            "#START_FileSystems\nInclude;MinimumInstallerVersion;InstallerVersionLessThan;DosType;Hash\n" +
            $"TRUE;2.0;9.9;PFS\\3,PDS\\3;{Md5("pfs")}\nTRUE;2.0;9.9;;{Md5("custom")}\n#END_FileSystems\n", InputDataSheet.ImagerVersion);
        var users = Put("user/renamed", "pfs");
        Put("own/Pfs3aio", "pfs");
        Put("own/other", "something else");

        var found = AmigaFileSystems.Find(sheet, Path.Combine(_root, "user"), Path.Combine(_root, "own"),
            Path.Combine(_root, "missing"));

        Assert.Equal(["PDS\\3", "PFS\\3"], found.Keys.Order(StringComparer.Ordinal));
        Assert.All(found.Values, path => Assert.Equal(users, path));
    }

    [Fact]
    public void The_built_in_data_lists_the_files_to_fetch_and_their_dos_types()
    {
        var sheet = InputDataSheet.LoadSnapshot();
        var rows = sheet["StartupFiles"].Where(r => r["PackageName"] == "PFS3AIO").ToList();

        Assert.Equal(["Pfs3aio", "Pfs3aio-custom"], rows.Select(r => r["FilestoCheck"]));
        Assert.Contains(sheet["FileSystems"], r => r["DosType"].Contains("PFS\\3") && r["Hash"] == rows[0]["FileHash"]);
    }
}
