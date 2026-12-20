// The Options window's log choices: removing old logs, the detailed log, and remembering the choices.
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Disk.Writing;
using Emu68Imager.Core.Install;
using Emu68Imager.Core.Settings;
using Microsoft.Extensions.Logging;

namespace Emu68Imager.Core.Tests.Install;

[Collection("Writes change the current folder")]
public sealed class LogOptionsTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();

    public void Dispose() => _dir.Delete(recursive: true);

    private string Make(string name)
    {
        var path = Path.Combine(_dir.FullName, name);
        File.WriteAllText(path, "x");
        return path;
    }

    private string[] Names() => Directory.GetFiles(_dir.FullName).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray()!;

    [Fact]
    public void Only_the_newest_writes_logs_are_kept()
    {
        Make("20261201000000_Emu68ImagerLog.txt");
        Make("20261202000000_Emu68ImagerLog.txt");
        Make("20261203000000_Emu68ImagerLog.txt");

        Assert.Equal(1, LogCleanup.Trim(_dir.FullName, 2));

        Assert.Equal(["20261202000000_Emu68ImagerLog.txt", "20261203000000_Emu68ImagerLog.txt"], Names());
    }

    [Fact]
    public void A_log_and_its_detailed_log_are_kept_or_removed_together()
    {
        Make("20261201000000_Emu68ImagerLog.txt");
        Make("20261201000000_Emu68ImagerHSTLog.txt");
        Make("20261202000000_Emu68ImagerLog.txt");

        Assert.Equal(2, LogCleanup.Trim(_dir.FullName, 1));

        Assert.Equal(["20261202000000_Emu68ImagerLog.txt"], Names());
    }

    [Fact]
    public void Files_that_are_not_the_imagers_logs_are_left_alone()
    {
        Make("notes.txt");
        Make("20261201_Emu68ImagerLog.txt");
        Make("20261201000000_Emu68ImagerLog.txt.bak");
        Make("20261201000000_Emu68ImagerLog.txt");
        Make("20261202000000_Emu68ImagerLog.txt");

        Assert.Equal(1, LogCleanup.Trim(_dir.FullName, 1));

        Assert.Equal(["20261201000000_Emu68ImagerLog.txt.bak", "20261201_Emu68ImagerLog.txt", "20261202000000_Emu68ImagerLog.txt",
            "notes.txt"], Names());
    }

    [Fact]
    public void A_missing_folder_or_a_number_below_one_removes_nothing()
    {
        Make("20261201000000_Emu68ImagerLog.txt");

        Assert.Equal(0, LogCleanup.Trim(Path.Combine(_dir.FullName, "nope"), 5));
        Assert.Equal(0, LogCleanup.Trim(_dir.FullName, 0));
        Assert.Single(Names());
    }

    [Fact]
    public void The_detailed_logs_name_matches_the_logs_time()
    {
        using var log = RunLog.Start(_dir.FullName, "3.0", new DateTime(2026, 12, 18, 13, 44, 27))!;

        Assert.Equal(Path.Combine(_dir.FullName, "20261218134427_Emu68ImagerHSTLog.txt"), log.DetailedPath);
    }

    [Fact]
    public void The_detailed_log_collects_what_the_library_says_until_it_is_stopped()
    {
        var path = Path.Combine(_dir.FullName, "detail.txt");

        using (HstLogging.WriteTo(path))
            HstLogging.Factory.CreateLogger("Test").LogInformation("Copying {Count} files", 3);
        HstLogging.Factory.CreateLogger("Test").LogInformation("after");

        var text = File.ReadAllText(path);
        Assert.Contains("Emu68 Imager Log - HST Detailed Log", text);
        Assert.Contains("[Information] Test: Copying 3 files", text);
        Assert.DoesNotContain("after", text);
    }

    [Fact]
    public void A_detailed_log_that_cant_be_made_is_skipped_without_an_error()
    {
        // A folder is where the file should be.
        Assert.Null(HstLogging.WriteTo(_dir.FullName));
    }

    [Fact]
    public void The_log_choices_are_off_by_default_and_remembered()
    {
        var path = Path.Combine(_dir.FullName, "preferences.txt");
        var fresh = new AppPreferences(path);
        Assert.False(fresh.DetailedLog);
        Assert.False(fresh.KeepNewestLogs);
        Assert.Equal(20, fresh.LogsToKeep);

        fresh.DetailedLog = true;
        fresh.KeepNewestLogs = true;
        fresh.LogsToKeep = 5;
        fresh.DownloadsAtOnce = 7;

        var again = new AppPreferences(path);
        Assert.True(again.DetailedLog);
        Assert.True(again.KeepNewestLogs);
        Assert.Equal(5, again.LogsToKeep);
        Assert.Equal(7, again.DownloadsAtOnce);
    }

    [Fact]
    public void The_number_of_logs_to_keep_stays_between_one_and_999()
    {
        var prefs = new AppPreferences { LogsToKeep = 0 };
        Assert.Equal(1, prefs.LogsToKeep);
        prefs.LogsToKeep = 5000;
        Assert.Equal(999, prefs.LogsToKeep);
    }

    [Fact]
    public async Task A_real_write_puts_the_librarys_own_messages_in_the_detailed_log()
    {
        var image = Path.Combine(_dir.FullName, "disk.vhd");
        var detail = Path.Combine(_dir.FullName, "detail.txt");

        string? error;
        using (HstLogging.WriteTo(detail))
            error = await new HstDiskWriter().Run([new CreateImageStep(image, 64 * 1024 * 1024),
                new InitPartitionTableStep(DiskType.Mbr, image),
                new AddTablePartitionStep(DiskType.Mbr, image, "0xB", "", 32 * 1024 * 1024, 2048)
            ]);

        Assert.Null(error);
        var lines = File.ReadAllLines(detail);
        // The header is four lines; the library adds its own after them.
        Assert.True(lines.Length > 4, "Nothing from the library was logged. " + string.Join("|", lines));
    }
}
