// The copy of the imager that writes the disk, started with administrator rights by
// ElevatedDiskJob as "<imager> --disk-job <folder>". It has no window. The two copies talk through
// files in the job folder:
//   job.json    the disk job (written by the imager)
//   log.txt     a line per message, as they happen (written by the worker)
//   stop        made by the imager to ask the worker to stop
//   result.txt  OK, STOPPED, or what went wrong (written by the worker last)
namespace Emu68Imager.Core.Disk.Writing;

public static class DiskJobWorker
{
    public const string Argument = "--disk-job";
    public const string JobFile = "job.json";
    public const string LogFile = "log.txt";
    public const string StopFile = "stop";
    public const string ResultFile = "result.txt";
    /// <summary>Made by the imager when the detailed log is on; the worker then writes <see cref="DetailFile"/>.</summary>
    public const string DetailedMarker = "detailed";
    public const string DetailFile = "detail.txt";
    public const string Worked = "OK";
    public const string Stopped = "STOPPED";

    /// <summary>Runs the job in <paramref name="folder"/> and writes the result. Returns the exit code: 0 when it worked.</summary>
    public static async Task<int> RunAsync(string folder, DiskJobRunner run)
    {
        string result;
        try
        {
            using var logFile = new StreamWriter(new FileStream(Path.Combine(folder, LogFile), FileMode.Append,
                FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { AutoFlush = true };
            var gate = new object();
            void Log(string line)
            {
                lock (gate) logFile.WriteLine(line);
            }

            using var detail = File.Exists(Path.Combine(folder, DetailedMarker))
                ? Install.HstLogging.WriteTo(Path.Combine(folder, DetailFile)) : null;
            using var stop = new CancellationTokenSource();
            string stopPath = Path.Combine(folder, StopFile);
            await using var watch = new Timer(_ =>
            {
                if (File.Exists(stopPath)) stop.Cancel();
            }, null, 250, 250);

            try
            {
                var job = DiskJob.FromJson(await File.ReadAllTextAsync(Path.Combine(folder, JobFile)).ConfigureAwait(false));
                result = await run(job, Log, stop.Token).ConfigureAwait(false) ?? Worked;
            }
            catch (OperationCanceledException)
            {
                result = Stopped;
            }
        }
        catch (Exception e)
        {
            result = e.Message;
        }

        await File.WriteAllTextAsync(Path.Combine(folder, ResultFile), result).ConfigureAwait(false);
        return result == Worked ? 0 : 1;
    }
}
