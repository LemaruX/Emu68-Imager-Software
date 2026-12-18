// "Keep only the newest logs": removes the older write logs from the Logs folder. A write's log and
// its detailed log share a time in their names, so they are kept or removed together. Only files
// named like the imager's own logs are touched; anything else in the folder is left alone.
using System.Text.RegularExpressions;

namespace Emu68Imager.Core.Install;

public static partial class LogCleanup
{
    [GeneratedRegex(@"^(\d{14})_Emu68Imager(HST)?Log\.txt$", RegexOptions.IgnoreCase)]
    private static partial Regex LogName();

    /// <summary>Keeps the newest <paramref name="keep"/> writes' logs and removes the rest.</summary>
    /// <returns>How many files were removed. A file that can't be removed is left, without stopping anything.</returns>
    public static int Trim(string folder, int keep)
    {
        if (keep < 1 || !Directory.Exists(folder))
            return 0;
        try
        {
            var byWrite = Directory.EnumerateFiles(folder)
                .Select(path => (Path: path, Match: LogName().Match(System.IO.Path.GetFileName(path))))
                .Where(file => file.Match.Success)
                .GroupBy(file => file.Match.Groups[1].Value, StringComparer.Ordinal)
                .OrderByDescending(write => write.Key, StringComparer.Ordinal)
                .Skip(keep);
            int removed = 0;
            foreach (var file in byWrite.SelectMany(write => write))
            {
                try
                {
                    File.Delete(file.Path);
                    removed++;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                }
            }
            return removed;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
