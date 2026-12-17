// The log file kept for each write.
using Emu68Imager.Core.Install;

namespace Emu68Imager.Core.Tests.Install;

public sealed class RunLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "e68-log-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    // As an editor reads a file another program is still writing.
    private static string[] ReadWhileOpen(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact]
    public void A_log_is_named_by_the_time_and_starts_with_the_version_and_computer()
    {
        using var log = RunLog.Start(Path.Combine(_folder, "Logs"), "3.0", new DateTime(2026, 12, 17, 22, 5, 9))!;

        Assert.Equal("20261217220509_Emu68ImagerLog.txt", Path.GetFileName(log.Path));
        log.Add("first line");
        log.Add("café");
        var lines = ReadWhileOpen(log.Path);   // readable while still open, as a tester may look mid-write
        Assert.Equal("Emu68 Imager Log", lines[0]);
        Assert.Contains("Log created at: 22:05:09", lines);
        Assert.Contains("Imager version: 3.0", lines);
        Assert.Contains(lines, l => l.StartsWith("Operating system: "));
        Assert.Equal(["first line", "café"], lines[^2..]);
    }

    [Fact]
    public async Task Lines_from_several_threads_arrive_whole()
    {
        using var log = RunLog.Start(_folder, "3.0", DateTime.Now)!;

        await Task.WhenAll(Enumerable.Range(0, 8).Select(t => Task.Run(() =>
        {
            for (int i = 0; i < 200; i++) log.Add($"thread {t} line {i}");
        })));

        var lines = ReadWhileOpen(log.Path).Where(l => l.StartsWith("thread ")).ToList();
        Assert.Equal(1600, lines.Count);
        Assert.All(lines, l => Assert.Matches(@"^thread \d line \d+$", l));
    }

    [Fact]
    public void A_log_that_cant_be_made_doesnt_stop_the_write()
    {
        Directory.CreateDirectory(_folder);
        var notAFolder = Path.Combine(_folder, "file");
        File.WriteAllText(notAFolder, "");

        Assert.Null(RunLog.Start(notAFolder, "3.0", DateTime.Now));
    }
}
