// The Amiga file systems that go in a disk's Rigid Disk Block. PFS3 is fetched from Aminet as the
// current imager's Get-StartupFiles does (the StartupFiles table), and the file systems to use are
// picked by MD5 from the user's folder and the imager's own (Get-AvailableAmigaFileSystems, with
// the FileSystems table).
using System.Security.Cryptography;
using Emu68Imager.Core.Archives;
using Emu68Imager.Core.Downloads;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Disk;

public static class AmigaFileSystems
{
    private const string Package = "PFS3AIO";

    private static IEnumerable<InputDataRow> Rows(InputDataSheet sheet) =>
        sheet["StartupFiles"].Where(r => r["PackageName"].Equals(Package, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Makes sure the file systems the imager fetches itself are in <paramref name="folder"/>,
    /// downloading them only when one is missing or has changed.
    /// </summary>
    /// <exception cref="DownloadFailedException">The archive couldn't be downloaded.</exception>
    public static async Task FetchAsync(InputDataSheet sheet, Downloader downloader, string downloadsFolder,
        string folder, CancellationToken cancel = default)
    {
        var wanted = Rows(sheet).ToList();
        if (wanted.All(r => Matches(Path.Combine(folder, r["FilestoCheck"]), r["FileHash"])))
            return;

        var downloads = wanted.DistinctBy(r => r["FileDownloadName"])
            .Select(r => new Download(r["FileDownloadName"], SourceKind.Aminet, [r["PackageName"]], r["SourceLocation"],
                r["SourceLocationBackup"], r["Hash"].Length > 0 ? r["Hash"] : null, "", "", ""))
            .ToList();
        var paths = await downloader.FetchAsync(downloads, downloadsFolder, cancel: cancel).ConfigureAwait(false);

        Directory.CreateDirectory(folder);
        foreach (var row in wanted)
        {
            using var archive = PackageArchive.Open(paths[row["FileDownloadName"]]);
            File.WriteAllBytes(Path.Combine(folder, row["FilestoCheck"]), archive.Read(row["FilestoCheck"]));
        }
    }

    /// <summary>
    /// The file to use for each DOS type, keyed as the sheet writes it (e.g. "PFS\3"), for
    /// <see cref="Writing.DiskWritePlan"/>. Where two folders hold the same file, the first is used.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Find(InputDataSheet sheet, params string[] folders)
    {
        var byHash = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in folders.Where(Directory.Exists))
            foreach (var file in Directory.EnumerateFiles(folder, "*",
                         new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
                byHash.TryAdd(Md5(file), file);

        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in sheet["FileSystems"])
            if (byHash.TryGetValue(row["Hash"], out var path))
                foreach (var dosType in row["DosType"].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    found[dosType] = path;
        return found;
    }

    private static bool Matches(string path, string md5) => File.Exists(path) && FileChecks.Md5Matches(path, md5);

    private static string Md5(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(MD5.HashData(file));
    }
}
