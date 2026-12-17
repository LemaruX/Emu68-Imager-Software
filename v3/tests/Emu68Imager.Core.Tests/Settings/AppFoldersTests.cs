using Emu68Imager.Core.Settings;
using Xunit;

namespace Emu68Imager.Core.Tests.Settings;

public sealed class AppFoldersTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("emu68-folders").FullName;

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_root, recursive: true);
    }

    private static string Put(string folder, string name)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        File.WriteAllText(path, "x");
        return path;
    }

    [Fact]
    public void CreateMakesTheCurrentImagersFolders()
    {
        new AppFolders(_root).Create();

        foreach (var name in new[]
        {
            "Settings", "Temp", "Logs", "Assets/AmigaFileSystems", "UserFiles/Kickstarts", "UserFiles/InstallMedia",
            "UserFiles/ExistingApplications", "UserFiles/ImportFiles", "UserFiles/SavedOutputImages", "UserFiles/FileSystems",
        })
            Assert.True(Directory.Exists(Path.Combine(_root, name)), name);
        Assert.True(File.Exists(Path.Combine(_root, "UserFiles", "ExistingApplications", "Put Miami and Roadshow Files here.txt")));
    }

    [Fact]
    public void ClearingTemporaryFilesKeepsDownloadsAndTheUsersFiles()
    {
        var folders = new AppFolders(_root);
        folders.Create();
        var download = Put(folders.Downloads, "package.lha");
        var extracted = Put(Path.Combine(folders.Downloads, "extracted"), "file");
        var readOnly = Put(Path.Combine(folders.InterimAmigaDrives, "Workbench", "C"), "Copy");
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);
        // Folders marked read-only, as a backup or sync tool did on a tester's machine.
        var emptyReadOnly = Path.Combine(folders.InterimAmigaDrives, "Emu68Boot", "Install");
        Directory.CreateDirectory(emptyReadOnly);
        foreach (var dir in new[] { emptyReadOnly, Path.GetDirectoryName(readOnly)!, folders.InterimAmigaDrives })
            File.SetAttributes(dir, File.GetAttributes(dir) | FileAttributes.ReadOnly);
        var rom = Put(folders.Kickstarts, "kick.rom");
        var notOurs = Put(Path.Combine(folders.Temp, "SomethingElse"), "keep");

        folders.ClearTemporaryFiles();

        Assert.True(File.Exists(download));
        Assert.True(File.Exists(rom));
        Assert.True(File.Exists(notOurs));
        Assert.False(File.Exists(extracted));
        Assert.False(Directory.Exists(folders.InterimAmigaDrives));

        folders.ClearDownloads();
        Assert.False(Directory.Exists(folders.Downloads));
    }

    [Fact]
    public void FilesGoBesideTheProgramWhenTheyCan()
    {
        var program = Directory.CreateDirectory(Path.Combine(_root, "program")).FullName;

        Assert.Equal(Path.GetFullPath(program), AppFolders.For(program, _root).Root);
        Assert.Empty(Directory.GetFileSystemEntries(program));
    }

    [Theory]
    [InlineData("Emu68 Imager.app/Contents/MacOS")]
    [InlineData("not-there")]
    public void FilesGoInDocumentsWhenTheProgramsFolderCantTakeThem(string program)
    {
        var path = Path.Combine(_root, program);
        if (program.Contains(".app"))
            Directory.CreateDirectory(path);

        Assert.Equal(Path.Combine(_root, "Emu68 Imager"), AppFolders.For(path, _root).Root);
    }
}
