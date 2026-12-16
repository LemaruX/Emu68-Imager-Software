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

    /// <summary>Where <see cref="Current"/> came from, for the user: "built-in copy" or "downloaded 16 Dec 2026".</summary>
    public static string Source { get; private set; } = "built-in copy";

    public static string DefaultSavedCopyPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Emu68 Imager", "input-data.tsv");

    /// <summary>Use the copy saved by an earlier download, if it's there and readable.</summary>
    public static bool UseSavedCopy(string? path = null)
    {
        path ??= DefaultSavedCopyPath;
        try
        {
            if (!File.Exists(path))
                return false;
            var sheet = InputDataSheet.Parse(File.ReadAllText(path, Encoding.UTF8), InputDataSheet.ImagerVersion);
            if (!LooksComplete(sheet))
                return false;
            Current = sheet;
            Source = $"downloaded {File.GetLastWriteTime(path):d MMM yyyy}";
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>
    /// Download the spreadsheet and save it. Returns the new data, or null if the download failed
    /// or wasn't a real input data sheet (a Google sign-in page, say); the saved copy is left alone then.
    /// </summary>
    public static async Task<InputDataSheet?> DownloadAsync(HttpClient client, string? savePath = null,
        CancellationToken cancel = default)
    {
        savePath ??= DefaultSavedCopyPath;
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
        Current = InputDataSheet.LoadSnapshot();
        Source = "built-in copy";
    }

    // Enough of the tables the pages rely on to be sure it's the real sheet.
    private static bool LooksComplete(InputDataSheet sheet) =>
        sheet["ScreenModesWB"].Count > 0 && sheet["ScreenModes"].Count > 0 && sheet["OSVersionstoInstall"].Count > 0;
}
