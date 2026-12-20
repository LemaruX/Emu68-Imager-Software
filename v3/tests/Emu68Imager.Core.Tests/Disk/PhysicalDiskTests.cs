// Writing to a physical disk: the steps (the current imager's wipe, then the same steps as an
// image), the check that the disk is still the same one, and the job the elevated copy runs.
// No physical disk is written here.
using Emu68Imager.Core.Disk;
using Emu68Imager.Core.Disk.Writing;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Tests.Disk;

[Collection("Writes change the current folder")]
public class PhysicalDiskTests
{
    private const long MB = 1024 * 1024;
    private static readonly Dictionary<string, string> Pfs3 = new() { [@"PFS\3"] = @"C:\fs\pfs3aio" };
    private static readonly TargetDisk Card = new("Disk 2", "Generic SD Card", 15_000 * MB, @"\disk2");

    private static DiskLayout Layout(DiskType type) =>
        DiskLayout.CreateDefault(DiskSetup.For(type, InputDataStore.Current), 2048 * MB);

    [Theory]
    [InlineData(DiskType.Mbr)]
    [InlineData(DiskType.Gpt)]
    public void A_disk_is_wiped_as_the_current_imager_does_then_set_up_as_an_image_is(DiskType type)
    {
        var layout = Layout(type);
        const string wipe = @"C:\temp\Clean.vhd";
        var files = new InterimFiles(@"C:\interim", InstallOsFiles: true);

        var disk = DiskWritePlan.ForDisk(layout, @"\disk2", wipe, Pfs3, files);
        var image = DiskWritePlan.ForImage(layout, @"\disk2", Pfs3, files);

        Assert.Empty(disk.Problems);
        Assert.Equal($"create disk \"{wipe}\" {5 * MB}", disk.Steps[0].CommandText);
        Assert.Equal($"write \"{wipe}\" \\disk2 --skip-unused-sectors FALSE", disk.Steps[1].CommandText);
        Assert.Equal(image.Steps.Skip(1), disk.Steps.Skip(2));
    }

    [Fact]
    public void A_job_reads_back_as_it_was_saved()
    {
        var plan = DiskWritePlan.ForDisk(Layout(DiskType.Gpt), Card.OutputPath, "Clean.vhd", Pfs3,
            new InterimFiles("interim", InstallOsFiles: true));
        var job = new DiskJob(Card, plan.Steps);

        var back = DiskJob.FromJson(job.ToJson());

        Assert.Equal(Card, back.Disk);
        Assert.Equal(job.Steps, back.Steps);
    }

    [Fact]
    public void The_disk_must_still_be_there_and_the_same()
    {
        Assert.Null(DiskJob.CheckDisk(Card, [Card]));
        Assert.Contains("isn't connected", DiskJob.CheckDisk(Card, []));
        Assert.Contains("isn't connected", DiskJob.CheckDisk(Card, [Card with { OutputPath = @"\disk3" }]));
        Assert.Contains("is now", DiskJob.CheckDisk(Card, [Card with { SizeBytes = Card.SizeBytes * 2 }]));
        Assert.Contains("is now", DiskJob.CheckDisk(Card, [Card with { Model = "Other USB Stick" }]));
    }

    [Fact]
    public async Task A_job_writes_nothing_without_administrator_rights_or_its_disk()
    {
        var job = new DiskJob(Card, [new CreateImageStep(Path.Combine(Path.GetTempPath(), "never.vhd"), MB)]);

        var result = await job.RunAsync(() => [], _ => { }, CancellationToken.None);

        // Test machines may run as administrator (GitHub's Windows machines do); then the missing disk stops it.
        Assert.Equal(Environment.IsPrivilegedProcess ? DiskJob.CheckDisk(Card, [])! : DiskJob.NeedsAdministrator, result);
    }

    [Fact]
    public async Task The_worker_passes_on_the_log_and_the_result()
    {
        var folder = NewFolder();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, DiskJobWorker.JobFile), new DiskJob(Card, []).ToJson());

            int code = await DiskJobWorker.RunAsync(folder, (job, log, _) =>
            {
                log($"one {job.Disk.Name}");
                log("two");
                return Task.FromResult<string?>(null);
            });

            Assert.Equal(0, code);
            Assert.Equal(DiskJobWorker.Worked, await File.ReadAllTextAsync(Path.Combine(folder, DiskJobWorker.ResultFile)));
            var lines = new List<string>();
            ElevatedDiskJob.PassOn(Path.Combine(folder, DiskJobWorker.LogFile), 0, lines.Add);
            Assert.Equal(["one Disk 2", "two"], lines);

            code = await DiskJobWorker.RunAsync(folder, (_, _, _) => Task.FromResult<string?>("Step 3 failed"));
            Assert.Equal(1, code);
            Assert.Equal("Step 3 failed", await File.ReadAllTextAsync(Path.Combine(folder, DiskJobWorker.ResultFile)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public async Task The_worker_stops_when_asked()
    {
        var folder = NewFolder();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, DiskJobWorker.JobFile), new DiskJob(Card, []).ToJson());

            var run = DiskJobWorker.RunAsync(folder, async (_, _, cancel) =>
            {
                await Task.Delay(Timeout.Infinite, cancel);
                return null;
            });
            await File.WriteAllTextAsync(Path.Combine(folder, DiskJobWorker.StopFile), "");

            Assert.Equal(1, await run.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Equal(DiskJobWorker.Stopped, await File.ReadAllTextAsync(Path.Combine(folder, DiskJobWorker.ResultFile)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Only_whole_log_lines_are_passed_on()
    {
        var folder = NewFolder();
        try
        {
            var log = Path.Combine(folder, "log.txt");
            File.WriteAllText(log, "first\r\nsecond\nhalf");
            var lines = new List<string>();

            long at = ElevatedDiskJob.PassOn(log, 0, lines.Add);
            Assert.Equal(["first", "second"], lines);

            File.AppendAllText(log, " done\n");
            ElevatedDiskJob.PassOn(log, at, lines.Add);
            Assert.Equal(["first", "second", "half done"], lines);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Paths_are_quoted_for_the_macOS_password_prompt()
    {
        Assert.Equal("\"/Applications/Emu68 \\\"Imager\\\".app\"", ElevatedDiskJob.AppleText("/Applications/Emu68 \"Imager\".app"));
        Assert.Equal("\"a\\\\b\"", ElevatedDiskJob.AppleText("a\\b"));
    }

    // The wipe with HST Imager's write command, here to an image file standing in for the disk:
    // the start of the disk is zeroed.
    [Fact]
    public async Task The_wipe_zeroes_the_start_of_the_disk()
    {
        var folder = NewFolder();
        try
        {
            var target = Path.Combine(folder, "disk.img");
            var old = new byte[8 * MB];
            Array.Fill(old, (byte)0xAA);
            await File.WriteAllBytesAsync(target, old);
            var wipe = Path.Combine(folder, "Clean.vhd");

            var error = await new HstDiskWriter().Run([new CreateImageStep(wipe, DiskWritePlan.WipeBytes), new WriteImageStep(wipe, target)]);

            Assert.Null(error);
            var after = await File.ReadAllBytesAsync(target);
            Assert.True(after.Length >= DiskWritePlan.WipeBytes);
            Assert.True(after.AsSpan(0, (int)DiskWritePlan.WipeBytes).IndexOfAnyExcept((byte)0) < 0);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "e68-job-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }
}
