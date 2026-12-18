// Starts a copy of the imager with administrator rights to run a disk job (DiskJobWorker), the way
// HST Imager's own app gets them: Windows asks with its usual prompt ("runas"), Linux with pkexec,
// macOS with an administrator password prompt (osascript). While the copy runs, its log is passed
// on line by line; Stop asks it to stop.
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Emu68Imager.Core.Settings;

namespace Emu68Imager.Core.Disk.Writing;

public static class ElevatedDiskJob
{
    // Windows' code for "The operation was canceled by the user", given when the prompt is answered No.
    private const int Cancelled = 1223;

    /// <summary>A runner that runs jobs in a copy of <paramref name="exePath"/>, using <paramref name="folder"/> for its files.</summary>
    /// <param name="detailedLogPath">
    /// Where to put what the disk-writing library says, or null to leave it out. The copy with administrator
    /// rights writes it in the job folder, and it is added to this file when that copy has finished.
    /// </param>
    public static DiskJobRunner Runner(string exePath, string folder, string? detailedLogPath = null) =>
        (job, log, cancel) => RunAsync(job, exePath, folder, log, cancel, detailedLogPath);

    public static async Task<string?> RunAsync(DiskJob job, string exePath, string folder, Action<string> log,
        CancellationToken cancel, string? detailedLogPath = null)
    {
        cancel.ThrowIfCancellationRequested();
        if (Directory.Exists(folder)) AppFolders.DeleteFolder(folder);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, DiskJobWorker.JobFile), job.ToJson(), cancel).ConfigureAwait(false);
        if (detailedLogPath is not null)
            await File.WriteAllTextAsync(Path.Combine(folder, DiskJobWorker.DetailedMarker), "", cancel).ConfigureAwait(false);

        log("Asking for administrator rights to write to the disk…");
        Process? process;
        try
        {
            process = Process.Start(StartInfo(exePath, folder));
        }
        catch (Win32Exception e) when (OperatingSystem.IsWindows() && e.NativeErrorCode == Cancelled)
        {
            return "Administrator rights weren't given, so nothing was written to the disk.";
        }
        if (process is null)
            return "The disk writer couldn't be started, so nothing was written to the disk.";

        using (process)
        {
            string logPath = Path.Combine(folder, DiskJobWorker.LogFile);
            var errors = process.StartInfo.RedirectStandardError ? process.StandardError.ReadToEndAsync(CancellationToken.None) : null;
            var exited = process.WaitForExitAsync(CancellationToken.None);
            long read = 0;
            bool stopAsked = false;
            while (!exited.IsCompleted)
            {
                read = PassOn(logPath, read, log);
                if (cancel.IsCancellationRequested && !stopAsked)
                {
                    stopAsked = true;
                    log("Stopping…");
                    await File.WriteAllTextAsync(Path.Combine(folder, DiskJobWorker.StopFile), "", CancellationToken.None)
                        .ConfigureAwait(false);
                }
                await Task.WhenAny(exited, Task.Delay(250, CancellationToken.None)).ConfigureAwait(false);
            }
            PassOn(logPath, read, log);
            if (detailedLogPath is not null)
                AddDetail(Path.Combine(folder, DiskJobWorker.DetailFile), detailedLogPath);

            string resultPath = Path.Combine(folder, DiskJobWorker.ResultFile);
            string? result = File.Exists(resultPath) ? (await File.ReadAllTextAsync(resultPath, CancellationToken.None)
                .ConfigureAwait(false)).Trim() : null;
            if (result == DiskJobWorker.Worked) return null;
            if (result == DiskJobWorker.Stopped) throw new OperationCanceledException(cancel);
            if (result is not null) return result;

            // The copy never ran the job: the password prompt was cancelled, or it couldn't start.
            string said = errors is null ? "" : (await errors.ConfigureAwait(false)).Trim();
            return "Administrator rights weren't given, or the disk writer couldn't start, so nothing was written " +
                   $"to the disk (exit code {process.ExitCode}{(said.Length > 0 ? ": " + said : "")}).";
        }
    }

    // The detailed log is the user's to keep, so it is copied from the job folder rather than written there by
    // a copy with administrator rights. A missing or locked file only means no detailed log.
    private static void AddDetail(string from, string to)
    {
        try
        {
            if (!File.Exists(from))
                return;
            using var source = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(to))!);
            using var target = new FileStream(to, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            source.CopyTo(target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static ProcessStartInfo StartInfo(string exePath, string folder)
    {
        if (OperatingSystem.IsWindows())
            return new ProcessStartInfo(exePath)
            {
                Verb = "runas",
                UseShellExecute = true,
                Arguments = $"{DiskJobWorker.Argument} \"{folder}\"",
            };

        if (OperatingSystem.IsMacOS())
        {
            // do shell script (quoted form of "<exe>") & " --disk-job " & (quoted form of "<folder>") with administrator privileges
            var script = $"do shell script (quoted form of {AppleText(exePath)}) & \" {DiskJobWorker.Argument} \" & " +
                         $"(quoted form of {AppleText(folder)}) with administrator privileges";
            var mac = new ProcessStartInfo("osascript") { UseShellExecute = false, RedirectStandardError = true };
            mac.ArgumentList.Add("-e");
            mac.ArgumentList.Add(script);
            return mac;
        }

        var linux = new ProcessStartInfo("pkexec") { UseShellExecute = false, RedirectStandardError = true };
        linux.ArgumentList.Add(exePath);
        linux.ArgumentList.Add(DiskJobWorker.Argument);
        linux.ArgumentList.Add(folder);
        return linux;
    }

    // An AppleScript string literal.
    public static string AppleText(string text) =>
        "\"" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    // Passes on the whole lines written since byte <paramref name="from"/>; returns where it got to.
    public static long PassOn(string logPath, long from, Action<string> log)
    {
        if (!File.Exists(logPath)) return from;
        byte[] bytes;
        try
        {
            using var stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length <= from) return from;
            stream.Position = from;
            bytes = new byte[stream.Length - from];
            stream.ReadExactly(bytes);
        }
        catch (IOException)
        {
            return from;
        }

        int end = Array.LastIndexOf(bytes, (byte)'\n');
        if (end < 0) return from;
        foreach (var line in Encoding.UTF8.GetString(bytes, 0, end).Split('\n'))
            log(line.TrimEnd('\r'));
        return from + end + 1;
    }
}
