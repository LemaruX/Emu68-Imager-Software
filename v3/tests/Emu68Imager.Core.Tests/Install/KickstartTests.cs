// Finding and copying Kickstart ROMs. The "ROMs" are made-up files of the right size, with their
// checksums in a made-up ROMHashes table; docs/original-imager-tests/Get-FoundKickstarts.ps1 runs
// the current imager's Compare-KickstartHashes on files like these and finds the same ROMs.
using System.Security.Cryptography;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;

namespace Emu68Imager.Core.Tests.Install;

public sealed class KickstartTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private string Roms => Path.Combine(_dir.FullName, "roms");
    private string Drives => Path.Combine(_dir.FullName, "drives");

    private static byte[] Content(byte seed, int size = 524288)
    {
        var bytes = new byte[size];
        Array.Fill(bytes, seed);
        return bytes;
    }

    private static readonly byte[] A1200 = Content(1), A600 = Content(2), A500 = Content(3, 262144), Encrypted = Content(4, 524299);

    private static InputDataSheet Sheet()
    {
        static string Hash(byte[] b) => Convert.ToHexString(MD5.HashData(b));
        return InputDataSheet.Parse(string.Join('\n',
            "#START_ROMHashes",
            "KickstartVersion;IncludeorExclude;ExcludeMessage;Hash;FriendlyName;FAT32Name;WHDLoadName",
            $"3.1,3.9;Include;;{Hash(A1200)};A1200 3.1;A1200.rom;kick40068.A1200",
            $"3.1,3.9;Exclude;Encrypted:;{Hash(Encrypted)};Encrypted 3.1;;",
            $";Include;;{Hash(A600)};A600 3.1;;kick40063.A600",
            $";Include;;{Hash(A500)};A500 1.3;;kick34005.A500"), new Version(2, 3));
    }

    private string Put(string name, byte[] bytes)
    {
        var path = Path.Combine(Roms, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private KickstartSearch Find(string version = "3.1", int maximum = 500) => KickstartFinder.Find(Roms, Sheet(), version, maximum);

    [Fact]
    public void Roms_are_found_by_checksum_in_the_folder_and_below_it()
    {
        var a500 = Put("one.bin", A500);
        var a1200 = Put(Path.Combine("sub", "two.bin"), A1200);
        Put("copy.bin", Content(1, 1000));

        var search = Find();

        Assert.Equal(a1200, search.Main!.Path);
        Assert.Equal([a500, a1200], search.Found.Select(r => r.Path));
        Assert.Equal(["kick34005.A500", "kick40068.A1200"], search.Found.Select(r => r.WhdLoadName));
        Assert.Equal(["kick40063.A600"], search.Missing.Select(r => r.WhdLoadName));
    }

    [Fact]
    public void Only_whdload_roms_leave_nothing_to_start_from()
    {
        Put("a600.rom", A600);

        var search = Find();

        Assert.Null(search.Main);
        Assert.Single(search.Found);
    }

    [Fact]
    public void For_another_workbench_the_rom_is_only_wanted_by_whdload()
    {
        Put("a1200.rom", A1200);

        var search = Find("3.2");

        Assert.Null(search.Main);
        Assert.Equal("", Assert.Single(search.Found).KickstartVersion);
    }

    [Fact]
    public void An_encrypted_rom_is_reported_only_when_there_is_no_other()
    {
        Put("enc.rom", Encrypted);

        var alone = Find();
        Assert.Null(alone.Main);
        Assert.Equal("Encrypted:", Assert.Single(alone.Found).ExcludeMessage);

        Put("good.rom", A1200);
        Assert.Equal("A1200 3.1", Assert.Single(Find().Found).FriendlyName);
    }

    [Fact]
    public void Too_many_files_stop_the_search_of_subfolders_and_then_of_the_folder()
    {
        Put("a.rom", A600);
        Put(Path.Combine("sub", "b.rom"), A1200);

        var folderOnly = Find(maximum: 1);
        Assert.Equal(KickstartSearchLimit.SubfoldersIgnored, folderOnly.Limit);
        Assert.Null(folderOnly.Main);

        Put("c.rom", A500);
        var nothing = Find(maximum: 1);
        Assert.Equal(KickstartSearchLimit.TooManyFiles, nothing.Limit);
        Assert.Empty(nothing.Found);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_rom_to_start_from_goes_on_the_boot_partition_and_whdload_roms_on_workbench(bool installOsFiles)
    {
        File.SetAttributes(Put("a1200.rom", A1200), FileAttributes.ReadOnly);
        Put("a600.rom", A600);

        KickstartInstaller.Write(Find().Found, installOsFiles, new InterimDrives(Drives));
        File.SetAttributes(Path.Combine(Roms, "a1200.rom"), FileAttributes.Normal);

        var written = Directory.GetFiles(Drives, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(Drives, f).Replace('\\', '/')).Order(StringComparer.Ordinal);
        Assert.Equal(installOsFiles
            ? ["Emu68Boot/A1200.rom", "System/Devs/Kickstarts/kick40063.A600", "System/Devs/Kickstarts/kick40068.A1200"]
            : ["Emu68Boot/A1200.rom"], written);
        Assert.Equal(A1200, File.ReadAllBytes(Path.Combine(Drives, "Emu68Boot", "A1200.rom")));
    }
}
