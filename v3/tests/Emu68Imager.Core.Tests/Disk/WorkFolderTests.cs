// HST Imager makes scratch files ("hst-imager.layer-*.bin") in the program's current folder. A Mac app opened
// from Finder starts in "/", which can't be written, so the writer works from a folder the imager chooses.
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Disk.Writing;

namespace Emu68Imager.Core.Tests.Disk;

[Collection("Writes change the current folder")]
public sealed class WorkFolderTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    [Fact]
    public async Task Copying_files_into_an_image_works_from_the_work_folder_and_puts_the_current_folder_back()
    {
        var source = Directory.CreateDirectory(Path.Combine(_dir.FullName, "src", "sub"));
        File.WriteAllText(Path.Combine(source.Parent!.FullName, "hello.txt"), "hi");
        File.WriteAllText(Path.Combine(source.FullName, "x.txt"), "x");
        var image = Path.Combine(_dir.FullName, "t.vhd");
        var work = Path.Combine(_dir.FullName, "work");
        var before = Environment.CurrentDirectory;

        var writer = new HstDiskWriter(workFolder: work);
        var error = await writer.Run([
            new CreateImageStep(image, 256L * 1024 * 1024),
            new InitPartitionTableStep(DiskType.Mbr, image),
            new AddTablePartitionStep(DiskType.Mbr, image, "0xB", "", 143165440, 2048),
            new FormatFat32Step(DiskType.Mbr, image, 1, "Emu68Boot"),
            new CopyFilesStep(source.Parent.FullName, Path.Combine(image, "mbr", "1"), false)]);

        Assert.True(error is null, error);
        Assert.True(Directory.Exists(work));
        Assert.Equal(before, Environment.CurrentDirectory);
        Assert.Empty(Directory.GetFiles(before, "hst-imager.layer-*"));
    }
}
