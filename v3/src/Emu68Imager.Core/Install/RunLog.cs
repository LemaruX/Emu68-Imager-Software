// The log file for one write, as the current imager keeps one (Write-Emu68ImagerLog): a new
// "<yyyyMMddHHmmss>_Emu68ImagerLog.txt" in the Logs folder, starting with the imager's version and
// the computer, then every line the Review page shows. The screen keeps the last few hundred
// lines; the file keeps all of them, so a tester can send it when something goes wrong.
// Settings are not written to it, as they include the Wi-Fi password.
using System.Runtime.InteropServices;
using System.Text;

namespace Emu68Imager.Core.Install;

public sealed class RunLog : IDisposable
{
    private readonly object _gate = new();
    private readonly StreamWriter _file;

    private RunLog(string path, StreamWriter file)
    {
        Path = path;
        _file = file;
    }

    /// <summary>Where the log is.</summary>
    public string Path { get; }

    /// <summary>Where this write's detailed log goes if it is on: beside the log, with the same time in its name.</summary>
    public string DetailedPath => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path)!,
        System.IO.Path.GetFileName(Path).Replace("_Emu68ImagerLog.txt", "_Emu68ImagerHSTLog.txt", StringComparison.Ordinal));

    /// <summary>
    /// Starts a log in <paramref name="folder"/>. Returns null, and the write goes on without one, when
    /// the file can't be made (a full or read-only disk): a missing log mustn't stop an install.
    /// </summary>
    public static RunLog? Start(string folder, string imagerVersion, DateTime now)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = System.IO.Path.Combine(folder, $"{now:yyyyMMddHHmmss}_Emu68ImagerLog.txt");
            var file = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete),
                new UTF8Encoding(false)) { AutoFlush = true };
            var log = new RunLog(path, file);
            log.Add("Emu68 Imager Log");
            log.Add("");
            log.Add($"Log created at: {now:HH:mm:ss}");
            log.Add("");
            log.Add($"Imager version: {imagerVersion}");
            log.Add($"Operating system: {RuntimeInformation.OSDescription}");
            log.Add($"Architecture: {RuntimeInformation.OSArchitecture}");
            log.Add($".NET: {RuntimeInformation.FrameworkDescription}");
            log.Add($"Running as administrator: {Environment.IsPrivilegedProcess}");
            log.Add("");
            return log;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Adds a line. Safe from any thread; a line that can't be written is dropped.</summary>
    public void Add(string line)
    {
        lock (_gate)
        {
            try
            {
                _file.WriteLine(line);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
            _file.Dispose();
    }
}
