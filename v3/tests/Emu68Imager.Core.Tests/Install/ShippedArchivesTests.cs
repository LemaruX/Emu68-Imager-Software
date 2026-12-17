// The archives built into the program, against the input data's checksums.
using Emu68Imager.Core.Downloads;
using Emu68Imager.Core.InputData;
using Emu68Imager.Core.Install;

namespace Emu68Imager.Core.Tests.Install;

public sealed class ShippedArchivesTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    [Fact]
    public void Every_local_archive_in_the_input_data_is_shipped_and_matches_its_hash()
    {
        ShippedArchives.WriteTo(_dir.FullName);

        var rows = InputDataSheet.LoadSnapshot()["PackageSources"].Where(r => r["SourceType"] == "Local - Archive").ToList();
        Assert.NotEmpty(rows);
        foreach (var row in rows)
            Assert.True(FileChecks.Md5Matches(Path.Combine(_dir.FullName, row["SourceLocation"]), row["Hash"]), row["SourceLocation"]);
    }
}
