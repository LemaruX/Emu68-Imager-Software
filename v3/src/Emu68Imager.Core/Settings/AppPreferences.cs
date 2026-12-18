// Choices about the imager itself on this computer. They are kept apart from the .e68 settings
// files: the current imager reads every setting in those, so they can't carry new ones.
using System.Globalization;
using Emu68Imager.Core.Downloads;

namespace Emu68Imager.Core.Settings;

public sealed class AppPreferences
{
    private const string AtOnceName = "DownloadsAtOnce";
    private const string DetailedLogName = "DetailedLog";
    private const string KeepLogsName = "KeepNewestLogs";
    private const string LogsToKeepName = "LogsToKeep";

    public const int DefaultLogsToKeep = 20;
    public const int FewestLogsToKeep = 1;
    public const int MostLogsToKeep = 999;

    private readonly string? _path;
    private int _downloadsAtOnce = Downloader.DefaultAtOnce;
    private bool _detailedLog;
    private bool _keepNewestLogs;
    private int _logsToKeep = DefaultLogsToKeep;

    /// <param name="path">The file to read and save, or null to keep the choices in memory only.</param>
    public AppPreferences(string? path = null)
    {
        _path = path;
        if (path is null)
            return;
        try
        {
            foreach (var line in File.ReadAllLines(path))
            {
                if (line.Split('=', 2) is not [var name, var text])
                    continue;
                switch (name)
                {
                    case AtOnceName when Number(text) is { } atOnce:
                        _downloadsAtOnce = Limit(atOnce);
                        break;
                    case DetailedLogName when bool.TryParse(text, out var detailed):
                        _detailedLog = detailed;
                        break;
                    case KeepLogsName when bool.TryParse(text, out var keep):
                        _keepNewestLogs = keep;
                        break;
                    case LogsToKeepName when Number(text) is { } logs:
                        _logsToKeep = LimitLogs(logs);
                        break;
                }
            }
        }
        // No file yet, or one that can't be read: start with the usual choices.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>How many files to download at once when downloading in parallel.</summary>
    public int DownloadsAtOnce
    {
        get => _downloadsAtOnce;
        set
        {
            if (Limit(value) == _downloadsAtOnce)
                return;
            _downloadsAtOnce = Limit(value);
            Save();
        }
    }

    /// <summary>Also keep what the disk-writing library says, in a second log file. Off unless asked for.</summary>
    public bool DetailedLog
    {
        get => _detailedLog;
        set
        {
            if (value == _detailedLog)
                return;
            _detailedLog = value;
            Save();
        }
    }

    /// <summary>Remove the older logs when a new one starts. Off unless asked for.</summary>
    public bool KeepNewestLogs
    {
        get => _keepNewestLogs;
        set
        {
            if (value == _keepNewestLogs)
                return;
            _keepNewestLogs = value;
            Save();
        }
    }

    /// <summary>How many writes' logs to keep when <see cref="KeepNewestLogs"/> is on.</summary>
    public int LogsToKeep
    {
        get => _logsToKeep;
        set
        {
            if (LimitLogs(value) == _logsToKeep)
                return;
            _logsToKeep = LimitLogs(value);
            Save();
        }
    }

    private static int? Number(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static int Limit(int number) => Math.Clamp(number, Downloader.FewestAtOnce, Downloader.MostAtOnce);

    private static int LimitLogs(int number) => Math.Clamp(number, FewestLogsToKeep, MostLogsToKeep);

    private void Save()
    {
        if (_path is null)
            return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            File.WriteAllText(_path,
                $"{AtOnceName}={_downloadsAtOnce.ToString(CultureInfo.InvariantCulture)}\n" +
                $"{DetailedLogName}={_detailedLog}\n" +
                $"{KeepLogsName}={_keepNewestLogs}\n" +
                $"{LogsToKeepName}={_logsToKeep.ToString(CultureInfo.InvariantCulture)}\n");
        }
        // Not being able to remember a preference is no reason to stop the user.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
