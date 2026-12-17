// Choices about the imager itself on this computer. They are kept apart from the .e68 settings
// files: the current imager reads every setting in those, so they can't carry new ones.
using System.Globalization;
using Emu68Imager.Core.Downloads;

namespace Emu68Imager.Core.Settings;

public sealed class AppPreferences
{
    private const string AtOnceName = "DownloadsAtOnce";
    private readonly string? _path;
    private int _downloadsAtOnce = Downloader.DefaultAtOnce;

    /// <param name="path">The file to read and save, or null to keep the choices in memory only.</param>
    public AppPreferences(string? path = null)
    {
        _path = path;
        if (path is null)
            return;
        try
        {
            foreach (var line in File.ReadAllLines(path))
                if (line.Split('=', 2) is [AtOnceName, var text]
                    && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                    _downloadsAtOnce = Limit(number);
        }
        // No file yet, or one that can't be read: start with the usual choices.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Emu68 Imager", "preferences.txt");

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

    private static int Limit(int number) => Math.Clamp(number, Downloader.FewestAtOnce, Downloader.MostAtOnce);

    private void Save()
    {
        if (_path is null)
            return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            File.WriteAllText(_path, $"{AtOnceName}={_downloadsAtOnce.ToString(CultureInfo.InvariantCulture)}\n");
        }
        // Not being able to remember a preference is no reason to stop the user.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
