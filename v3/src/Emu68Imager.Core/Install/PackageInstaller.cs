// Puts the packages' files on the Amiga drives, as the current imager's Get-InstallRequirements
// (which archive each file comes from) and Write-PackageInstallLines (reading and writing them) do.
//
// Each file of PackageFiles.For comes from a downloaded archive, a .card file, or something on the
// user's computer (an archive shipped with the imager, or the user's own Roadshow, Miami or
// Picasso96 files). A SourcePath with "*" in it is matched against the archive's files; if the
// destination's last part has a "*" too, each match goes into that folder under its own name.
// config.txt and cmdline.txt are made from their templates, the documentation pages are rewritten,
// and icons marked ModifyInfoFile are kept for a later step instead of being written.
//
// Deliberate differences from the current imager:
// - Downloads are installed in the order of the download list, then the user's files, every time.
//   The current imager does that one way round when downloading one file at a time, and the other
//   (user files first, then downloads as they finish) when downloading in parallel.
// - An archive is opened once even if two packages name it (the current imager installs it again).
// - cmdline.txt gets the bus test the same way round as config.txt (ORIGINAL-IMAGER-ISSUES.md 13).
// - A file that isn't in its archive stops the install with its name, instead of an error per file.
// - A download that isn't a .lha, .zip or .lzx (genet.device) is copied as it is, like a .card file;
//   the current imager stops there (ORIGINAL-IMAGER-ISSUES.md 19).
using System.Text;
using System.Text.RegularExpressions;
using Emu68Imager.Core.Archives;
using Emu68Imager.Core.Boot;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Install;

/// <summary>Something on the user's computer a package's files come from (Get-PackageLocalList).</summary>
/// <param name="Path">An archive, or for "UserFiles - Local - Files" a folder.</param>
public sealed record LocalSource(string PackageName, string Path);

/// <summary>An archive (or folder, or .card file) and the files to take from it.</summary>
public sealed record InstallSource(string Path, IReadOnlyList<PackageFile> Files);

/// <summary>What config.txt and cmdline.txt are made with.</summary>
/// <param name="BusTest">"Enable Bup Test on first boot" (EnableBupTest).</param>
/// <param name="Release">Emu68VersionType is "Release"; config.txt then never gets the bus test.</param>
/// <param name="KickstartRomPath">The Kickstart's FAT32 name.</param>
public sealed record BootFileChoices(
    BootSettings Settings, bool BusTest, bool Release, string KickstartRomPath, string CustomKickstartRomPath,
    IReadOnlyList<InputDataRow> ScreenModes);

/// <summary>An icon to change later rather than copy (a row with ModifyInfoFile).</summary>
public sealed record IconToChange(byte[] Icon, string SourceLocation, string SourcePath, string DestinationPath);

public static class PackageInstaller
{
    private static readonly string[] LocalSourceTypes = ["UserFiles - Local - Files", "UserFiles - Local - Archive", "Local - Archive"];
    private static readonly string[] WebSourceTypes = ["Web - Github", "Web - Aminet", "Web - AminetSearch", "Web"];

    /// <summary>
    /// Groups the files by where they come from, in the order they're installed: the downloads in the
    /// order given, then the local sources. A file whose package is in <paramref name="local"/> and
    /// whose SourceType is a local one comes from there; any other from the downloads folder.
    /// Files from somewhere in neither list aren't installed, as in the current imager.
    /// </summary>
    /// <param name="downloads">The downloaded files' names (SourceLocation), in download list order.</param>
    public static IReadOnlyList<InstallSource> Sources(IEnumerable<PackageFile> files, string downloadsFolder,
        IEnumerable<string> downloads, IReadOnlyList<LocalSource> local)
    {
        var localPaths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var source in local)
            localPaths[source.PackageName] = source.Path;   // the last one wins, as in the current imager's lookup

        var byPath = new Dictionary<string, List<PackageFile>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var path = localPaths.TryGetValue(file.PackageName, out var localPath) && LocalSourceTypes.Contains(file.SourceType)
                && !string.IsNullOrWhiteSpace(localPath)
                ? localPath
                : Path.Combine(downloadsFolder, file.SourceLocation);
            if (!byPath.TryGetValue(path, out var list))
                byPath[path] = list = [];
            list.Add(file);
        }

        return downloads.Select(name => Path.Combine(downloadsFolder, name))
            .Concat(local.Select(l => l.Path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(byPath.ContainsKey)
            .Select(path => new InstallSource(path, byPath[path]))
            .ToList();
    }

    /// <summary>Writes one source's files to the drives (Write-PackageInstallLines).</summary>
    /// <exception cref="FileNotFoundException">A file isn't in its archive.</exception>
    public static void Install(InstallSource source, InterimDrives drives, BootFileChoices boot, ICollection<IconToChange> icons)
    {
        var extension = Path.GetExtension(source.Path).ToLowerInvariant();
        var isFolder = source.Files.Count > 0 && source.Files[0].SourceType == "UserFiles - Local - Files";

        if (isFolder || !IsArchive(source.Path))
        {
            // A folder of the user's files, or a plain file such as a .card, which is read from the downloads folder.
            var folder = isFolder ? source.Path : Path.GetDirectoryName(source.Path)!;
            foreach (var file in source.Files)
                Put(file, file.SourcePath, drives.PathOf(file.Drive, file.DestinationPath),
                    File.ReadAllBytes(Path.Combine(folder, file.SourcePath.Replace('\\', Path.DirectorySeparatorChar))), drives, boot, icons);
            return;
        }

        using var archive = PackageArchive.Open(source.Path);
        IReadOnlyList<string>? names = null;
        foreach (var file in source.Files)
            foreach (var (sourcePath, destination) in Expand(file, () => names ??= archive.NamesForWildcards, drives))
            {
                var bytes = extension == ".zip" && file.ArchiveInArchive.Length > 0
                    ? archive.Read(file.ArchiveInArchive)
                    : Read(archive, sourcePath, file, source.Path);
                if (file.ArchiveInArchive.Length > 0)
                {
                    if (!file.ArchiveInArchive.EndsWith(".lha", StringComparison.OrdinalIgnoreCase))
                        throw new NotSupportedException($"{file.ArchiveInArchive} in {Path.GetFileName(source.Path)} isn't a .lha file.");
                    using var inner = PackageArchive.OpenLha(bytes);
                    bytes = Read(inner, sourcePath, file, file.ArchiveInArchive);
                }
                Put(file, sourcePath, destination, bytes, drives, boot, icons);
            }
    }

    /// <summary>The files a row stands for, and where each goes.</summary>
    private static IEnumerable<(string SourcePath, string Destination)> Expand(PackageFile file, Func<IReadOnlyList<string>> names, InterimDrives drives)
    {
        if (!file.SourcePath.Contains('*'))
        {
            yield return (file.SourcePath, drives.PathOf(file.Drive, file.DestinationPath));
            yield break;
        }
        var (parent, leaf) = Split(file.DestinationPath);
        foreach (var name in names().Where(n => Wildcard.IsLike(n, file.SourcePath)))
            yield return (name, leaf.Contains('*')
                ? drives.PathOf(file.Drive, parent.Length > 0 ? $"{parent}\\{Split(name).Leaf}" : Split(name).Leaf)
                : drives.PathOf(file.Drive, file.DestinationPath));
    }

    private static bool IsArchive(string path) => Path.GetExtension(path).ToLowerInvariant() is ".lha" or ".zip" or ".lzx";

    private static (string Parent, string Leaf) Split(string amigaPath)
    {
        var cut = amigaPath.LastIndexOf('\\');
        return cut < 0 ? ("", amigaPath) : (amigaPath[..cut], amigaPath[(cut + 1)..]);
    }

    private static byte[] Read(PackageArchive archive, string sourcePath, PackageFile file, string archivePath)
    {
        try
        {
            return archive.Read(sourcePath);
        }
        catch (FileNotFoundException)
        {
            // The size says whether the whole file is there, for someone looking into it.
            var size = File.Exists(archivePath) ? $" ({new FileInfo(archivePath).Length:N0} bytes)" : " (the file is missing)";
            throw new FileNotFoundException($"{sourcePath} for {file.PackageName} isn't in {Path.GetFileName(archivePath)}{size}.");
        }
    }

    private static void Put(PackageFile file, string sourcePath, string destination, byte[] bytes,
        InterimDrives drives, BootFileChoices boot, ICollection<IconToChange> icons)
    {
        switch (file.SourceType)
        {
            case "Local - Files - Config.txt":
            {
                var template = Encoding.UTF8.GetString(bytes);
                string Config(bool busTest) => BootFiles.ConfigTxt(template, boot.Settings, busTest, boot.KickstartRomPath,
                    boot.CustomKickstartRomPath, boot.ScreenModes);
                var busTest = boot.BusTest && !boot.Release;
                drives.Write(destination, BootFiles.Encode(Config(busTest)));
                if (busTest)
                    drives.Write(destination + ".bak", BootFiles.Encode(Config(false)));   // put back after the first boot
                break;
            }
            case "Local - Files - Cmdline.txt":
            {
                var template = Encoding.UTF8.GetString(bytes);
                drives.Write(destination, BootFiles.Encode(BootFiles.CmdlineTxt(template, boot.Settings, boot.BusTest)));
                if (boot.BusTest)
                    drives.Write(destination + ".bak", BootFiles.Encode(BootFiles.CmdlineTxt(template, boot.Settings, false)));
                break;
            }
            case "Local - Archive" or "UserFiles - Local - Files" or "UserFiles - Local - Archive":
            case var _ when !IsArchive(file.SourceLocation):
                drives.Write(destination, bytes);
                break;
            case "Web - Github Emu68 Documentation":
                switch (Path.GetExtension(sourcePath).ToLowerInvariant())
                {
                    case ".png": drives.Write(destination, bytes); break;
                    case ".html": drives.Write(destination, BootFiles.Encode(DocumentationPage(Encoding.UTF8.GetString(bytes)))); break;
                    default: throw new NotSupportedException($"Unexpected documentation file {sourcePath}.");
                }
                break;
            case var type when WebSourceTypes.Contains(type):
                if (file.ModifyInfoFile)
                    icons.Add(new IconToChange(bytes, file.SourceLocation, sourcePath, destination));
                else
                    drives.Write(destination, bytes);
                break;
            default:
                throw new NotSupportedException($"Unexpected SourceType \"{file.SourceType}\" for {file.PackageName}.");
        }
    }

    /// <summary>
    /// A documentation page as Update-Emu68ImagerDocumentation and Export-TextFile leave it. The
    /// current imager means to point site links at the installed pages, but it always uses the
    /// form for pages below the top one (ORIGINAL-IMAGER-ISSUES.md 18), and today's pages don't use
    /// these links, so nothing changes except line endings.
    /// </summary>
    public static string DocumentationPage(string page) =>
        string.Join("\n", page.Split('\n').Select(line =>
        {
            line = Regex.Replace(line, "<a href=\"/Emu68-Imager/", "<a href=\"../html/", RegexOptions.IgnoreCase);
            line = Regex.Replace(line, "<a href=\"https://mja65.github.io/Emu68-Imager/", "<a href=\"../index.html", RegexOptions.IgnoreCase);
            line = Regex.Replace(line, "<img src=\"/Emu68-Imager/images", "<img src=\"../images", RegexOptions.IgnoreCase);
            return line.Replace("\r", "", StringComparison.Ordinal);
        }));
}
