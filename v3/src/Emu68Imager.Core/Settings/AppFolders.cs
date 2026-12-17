// The folders the imager keeps its files in, laid out as the current imager's (SetVariables.ps1):
// UserFiles, Settings, Temp and Logs beside the program. Where the program's own folder can't take
// them (inside a macOS app, or a read-only place), they go in "Emu68 Imager" under Documents.
namespace Emu68Imager.Core.Settings;

public sealed class AppFolders(string root)
{
    private const string PutFilesHere = "Put Miami and Roadshow Files here.txt";

    public string Root { get; } = Path.GetFullPath(root);

    // The user's own files, and the images they make.
    public string UserFiles => Under("UserFiles");
    public string Kickstarts => Under("UserFiles", "Kickstarts");
    public string InstallMedia => Under("UserFiles", "InstallMedia");
    /// <summary>Full Roadshow, Miami and Picasso96.</summary>
    public string ExistingApplications => Under("UserFiles", "ExistingApplications");
    public string ImportFiles => Under("UserFiles", "ImportFiles");
    public string SavedOutputImages => Under("UserFiles", "SavedOutputImages");
    /// <summary>File systems the user adds.</summary>
    public string FileSystems => Under("UserFiles", "FileSystems");

    /// <summary>File systems the imager fetches itself.</summary>
    public string AmigaFileSystems => Under("Assets", "AmigaFileSystems");

    /// <summary>.e68 settings files.</summary>
    public string Settings => Under("Settings");

    public string Temp => Under("Temp");
    /// <summary>Downloaded files. They are kept from one run to the next.</summary>
    public string Downloads => Under("Temp", "WebPackagesDownload");
    /// <summary>One folder for each partition, filled before the disk is written.</summary>
    public string InterimAmigaDrives => Under("Temp", "InterimAmigaDrives");

    public string Logs => Under("Logs");

    public string PreferencesFile => Under("preferences.txt");
    /// <summary>The last download of the input data spreadsheet.</summary>
    public string InputDataFile => Under("Temp", "InputData", "input-data.tsv");

    private string Under(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>The folders for the program in <paramref name="programFolder"/>.</summary>
    public static AppFolders For(string programFolder, string documentsFolder) =>
        new(CanHoldFiles(programFolder) ? programFolder : Path.Combine(documentsFolder, "Emu68 Imager"));

    public static AppFolders Default()
    {
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolderOption.DoNotVerify);
        if (documents.Length == 0)
            documents = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return For(AppContext.BaseDirectory, documents);
    }

    private static bool CanHoldFiles(string folder)
    {
        // Writing inside an app bundle breaks its signature, and an update replaces it.
        if (folder.Replace('\\', '/').Contains(".app/Contents/", StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            var probe = Path.Combine(folder, $".write-test-{Guid.NewGuid():N}");
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Makes any folder that is missing (Confirm-DefaultPaths).</summary>
    public void Create()
    {
        foreach (var folder in new[]
        {
            Settings, SavedOutputImages, ExistingApplications, InstallMedia, ImportFiles, Kickstarts,
            FileSystems, AmigaFileSystems, Temp, Logs,
        })
            Directory.CreateDirectory(folder);
        var note = Path.Combine(ExistingApplications, PutFilesHere);
        if (!File.Exists(note))
            File.WriteAllBytes(note, []);
    }

    /// <summary>
    /// Removes what an earlier run left in Temp, keeping the downloaded files (Remove-TempFolderFiles).
    /// Only folders the imager makes are removed, in case a Temp folder was there already.
    /// </summary>
    public void ClearTemporaryFiles()
    {
        DeleteFolder(InterimAmigaDrives);
        if (Directory.Exists(Downloads))
            foreach (var folder in Directory.GetDirectories(Downloads))
                DeleteFolder(folder);
    }

    /// <summary>"Delete Existing Downloaded Files" (Remove-DownloadedFiles).</summary>
    public void ClearDownloads() => DeleteFolder(Downloads);

    internal static void DeleteFolder(string folder)
    {
        if (!Directory.Exists(folder))
            return;
        // Copies of read-only media files are read-only themselves, and Windows won't delete a
        // read-only file or folder. Folders can be marked read-only by other programs too (backup
        // and sync tools have been seen doing it), so the mark is cleared from both.
        // Links aren't followed, so nothing outside the folder is changed.
        var everything = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var file in Directory.EnumerateFiles(folder, "*", everything))
            File.SetAttributes(file, FileAttributes.Normal);
        foreach (var dir in Directory.EnumerateDirectories(folder, "*", everything).Append(folder))
            ClearReadOnly(dir);
        Directory.Delete(folder, recursive: true);
    }

    private static void ClearReadOnly(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReadOnly) != 0)
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
    }
}
