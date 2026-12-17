// Where the imager's input data comes from. The current imager downloads the spreadsheet every
// time it starts and stops if it can't. v3 does the same download but never stops: it keeps the
// last good download on disk, and has a built-in copy of the small tables for a first start
// with no internet.
//
//   1. A copy saved by an earlier download (UseSavedCopy), if there is one.
//   2. The built-in copy (snapshot.txt).
//
// RefreshAsync downloads the spreadsheet and saves it for the next start. It only replaces the
// data in use when asked to, so the pages never change under the user.
using System.Text;

namespace Emu68Imager.Core.InputData;

public static class InputDataStore
{
    /// <summary>The spreadsheet and sheet (gid) the current imager reads (SetVariables.ps1).</summary>
    public const string DownloadUrl =
        "https://docs.google.com/spreadsheets/d/1GeggL_zOH4MpJs-Kx0ywXR6RyOwLbp7Wb0_9qcTYftw/export?format=tsv&gid=765528653";

    /// <summary>The data the pages use. Starts as the built-in copy.</summary>
    public static InputDataSheet Current { get; private set; } = InputDataSheet.LoadSnapshot();

    /// <summary>
    /// The newest complete data (an earlier download, or this start's), for searching the user's
    /// folders and for installing. Null until there is one.
    /// </summary>
    public static InputDataSheet? Full { get; private set; }

    /// <summary>Where <see cref="Current"/> came from, for the user: "built-in copy" or "downloaded 16 Dec 2026".</summary>
    public static string Source { get; private set; } = "built-in copy";

    /// <summary>
    /// Where the newest complete data came from, which an install uses and the sidebar shows:
    /// "built-in copy" until a complete sheet has been downloaded, then "downloaded 16 Dec 2026".
    /// <see cref="Source"/> is about the data the pages loaded, which can be older.
    /// </summary>
    public static string LatestSource { get; private set; } = "built-in copy";

    /// <summary>Raised, from any thread, when a download makes <see cref="LatestSource"/> newer.</summary>
    public static event Action? LatestChanged;

    /// <summary>Use the copy saved by an earlier download, if it's there and readable.</summary>
    public static bool UseSavedCopy(string path)
    {
        try
        {
            if (!File.Exists(path))
                return false;
            var sheet = InputDataSheet.Parse(File.ReadAllText(path, Encoding.UTF8), InputDataSheet.ImagerVersion);
            if (!LooksComplete(sheet))
                return false;
            Current = sheet;
            Source = $"downloaded {File.GetLastWriteTime(path):d MMM yyyy}";
            if (HasFileTables(sheet))
            {
                Full = sheet;
                LatestSource = Source;
            }
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>
    /// Download the spreadsheet and save it. Returns the new data, or null if the download failed
    /// or wasn't a real input data sheet (a Google sign-in page, say); the saved copy is left alone then.
    /// </summary>
    public static async Task<InputDataSheet?> DownloadAsync(HttpClient client, string savePath,
        CancellationToken cancel = default)
    {
        try
        {
            var text = await client.GetStringAsync(DownloadUrl, cancel).ConfigureAwait(false);
            var sheet = InputDataSheet.Parse(text, InputDataSheet.ImagerVersion);
            if (!LooksComplete(sheet))
                return null;

            Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
            var temp = savePath + ".saving";
            await File.WriteAllTextAsync(temp, text, new UTF8Encoding(false), cancel).ConfigureAwait(false);
            File.Move(temp, savePath, overwrite: true);
            if (HasFileTables(sheet))
            {
                Full = sheet;
                LatestSource = $"downloaded {DateTime.Now:d MMM yyyy}";
                LatestChanged?.Invoke();
            }
            return sheet;
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) { return null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>Use the data from a download (this is what the next start picks up anyway).</summary>
    public static void Use(InputDataSheet sheet)
    {
        Current = sheet;
        Source = $"downloaded {DateTime.Now:d MMM yyyy}";
    }

    /// <summary>Back to the built-in copy. For tests.</summary>
    public static void UseBuiltIn()
    {
        Full = null;
        Current = InputDataSheet.LoadSnapshot();
        Source = "built-in copy";
        LatestSource = "built-in copy";
    }

    /// <summary>Whether a sheet has the tables an install needs. The built-in copy doesn't.</summary>
    public static bool HasFileTables(InputDataSheet sheet) =>
        sheet["OSFilestoInstall"].Count > 0 && sheet["PackagestoInstall"].Count > 0 && sheet["InstallMediaHashes"].Count > 0;

    /// <summary>The data for an install: the one in use when it is complete, otherwise a new download. Null if that fails.</summary>
    public static async Task<InputDataSheet?> ForInstallAsync(HttpClient client, string savePath, CancellationToken cancel = default) =>
        Full ?? await DownloadAsync(client, savePath, cancel).ConfigureAwait(false);

    // Enough of the tables the pages rely on to be sure it's the real sheet.
    private static bool LooksComplete(InputDataSheet sheet) =>
        sheet["ScreenModesWB"].Count > 0 && sheet["ScreenModes"].Count > 0 && sheet["OSVersionstoInstall"].Count > 0;
}
