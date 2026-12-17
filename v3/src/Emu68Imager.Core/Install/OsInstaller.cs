// Puts Workbench on the drives from the user's install media, as the current imager's
// Write-OSInstallLines does: each OSFilestoInstall row names a file on an ADF, the OS 3.9 CD, or a
// Boing Bag archive (whose files are in a password-protected zip inside it, marked "AiA\").
// Compressed files (.Z) are unpacked, protection bits go into _UAEFSDB.___ files, and
// WBConfig.prefs gets the chosen backdrop setting. Three kinds of file aren't written here but kept
// for later steps: default icons (also written if they have a destination), icons to change, and
// scripts to change.
//
// Deliberate differences from the current imager:
// - A file or medium that's missing stops the install with its name.
// - ADF paths match whichever slash the input data uses, so "Update/Disk.info" (the Standard
//   icon set's default disk icon for 3.1 and 3.2) is found; the current imager stops there
//   (ORIGINAL-IMAGER-ISSUES.md, issue 21).
// - Rows from one medium stay in the input data's order. Windows PowerShell's Sort-Object isn't
//   stable, so the current imager mixes them up. That only changes which spelling a folder gets
//   when rows spell it differently (Classes\DataTypes or Classes\Datatypes) and the order of
//   records in _UAEFSDB.___; given the same order, both write identical files.
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Install;

/// <summary>One OSFilestoInstall row.</summary>
/// <param name="SourceLocation">The install medium, e.g. "Workbench3_1".</param>
/// <param name="DestinationPath">Where it goes on the drive, or empty for a file only kept for later.</param>
public sealed record OsFile(string SourceLocation, string SourcePath, string Drive, string DestinationPath, bool Decompress,
    string ProtectionBits, bool DefaultIcon, bool ScriptModify, bool ModifyInfoFile, string OsPrefsFile);

/// <summary>A found install medium.</summary>
/// <param name="InstallMedia">"Disk", "CD" or "Archive".</param>
public sealed record MediumToUse(string Path, string InstallMedia, string ArchiveInArchive, string ArchiveInArchivePassword);

/// <summary>An icon from the install media that new drawers and drives get copies of.</summary>
public sealed record DefaultIcon(string SourceLocation, string SourcePath, byte[] Icon);

/// <summary>A script that's changed in a later step and then written.</summary>
/// <param name="ScriptSource">Its DestinationPath in the input data.</param>
public sealed record ScriptToChange(string ScriptSource, string DestinationPath, byte[] Bytes);

public sealed class OsInstallResult
{
    public List<DefaultIcon> DefaultIcons { get; } = [];
    public List<IconToChange> IconsToChange { get; } = [];
    public List<ScriptToChange> Scripts { get; } = [];
}

public static class OsInstaller
{
    /// <summary>The OSFilestoInstall rows for the choices, by install medium (Get-InputFileCSV, then Sort-Object SourceLocation).</summary>
    public static IReadOnlyList<OsFile> Files(InputDataSheet sheet, FileChoices choices) =>
        sheet["OSFilestoInstall"].Where(r => PackageFiles.IsFor(r, choices))
            .Select(r => new OsFile(r["SourceLocation"], r["SourcePath"], r["DrivetoInstall"], r["DestinationPath"],
                r.GetBool("DecompressFile"), r["ProtectionBits"], r.GetBool("DefaultIcons"), r.GetBool("ScriptModifyFile"),
                r.GetBool("ModifyInfoFile"), r["OSPrefsFile"]))
            .OrderBy(f => f.SourceLocation, StringComparer.InvariantCultureIgnoreCase)   // stable, like PowerShell's sort
            .ToList();

    /// <param name="media">The found media by name (SourceLocation).</param>
    /// <param name="backdrop">"Workbench backdrop" (WorkbenchBackDropEnabled).</param>
    /// <exception cref="FileNotFoundException">A medium, or a file on one, is missing.</exception>
    public static OsInstallResult Install(IEnumerable<OsFile> files, IReadOnlyDictionary<string, MediumToUse> media,
        InterimDrives drives, bool backdrop)
    {
        var result = new OsInstallResult();
        var fromCd = new List<(OsFile File, string? Destination)>();
        string? cdPath = null;
        string? current = null;
        MediumToUse? medium = null;
        AmigaAdf.UnAdfEngine? adf = null;
        Dictionary<string, AmigaAdf.AdfEntry>? adfFiles = null;
        AmigaLha.LhaArchive? archive = null;
        PowerShellZip.ZipArchiveSession? inner = null;
        try
        {
            foreach (var file in files)
            {
                if (!string.Equals(file.SourceLocation, current, StringComparison.OrdinalIgnoreCase))   // PowerShell's -ne
                {
                    current = file.SourceLocation;
                    inner?.Dispose();
                    (adf, adfFiles, archive, inner) = (null, null, null, null);
                    medium = media.TryGetValue(current, out var m) ? m
                        : throw new FileNotFoundException($"The install media {current} wasn't found.");
                    switch (medium.InstallMedia)
                    {
                        case "CD":
                            cdPath = medium.Path;
                            break;
                        case "Archive":
                            archive = AmigaLha.LhaEngine.OpenArchive(medium.Path, '_', false);
                            if (medium.ArchiveInArchive.Length > 0)
                                inner = PowerShellZip.ZipDecryptor.Open(Entry(archive, medium.ArchiveInArchive, medium.Path).ReadAllBytes(),
                                    medium.ArchiveInArchivePassword);
                            break;
                        case "Disk":
                            adf = new AmigaAdf.UnAdfEngine();
                            adf.Load(medium.Path, '_');
                            adfFiles = new(StringComparer.OrdinalIgnoreCase);
                            foreach (var entry in adf.GetAllEntries(false))
                                adfFiles[AdfKey(entry.RelativeWindowsPathUnSanitised)] = entry;
                            break;
                        default:
                            throw new NotSupportedException($"Unexpected install media type \"{medium.InstallMedia}\" for {current}.");
                    }
                }

                string? destination = null;
                if (!string.IsNullOrWhiteSpace(file.DestinationPath))
                {
                    destination = drives.PathOf(file.Drive, file.DestinationPath);
                    drives.CreateFolder(Path.GetDirectoryName(destination)!);
                }

                byte[]? bytes = null;
                switch (medium!.InstallMedia)
                {
                    case "Archive":
                        var path = file.SourcePath.Replace('\\', '/');
                        if (path.StartsWith("AiA/", StringComparison.OrdinalIgnoreCase))
                            bytes = (inner?.GetEntry(path.Replace("AiA/", "", StringComparison.Ordinal))
                                ?? throw Missing(file, medium)).GetBytes();
                        else
                            bytes = Entry(archive!, file.SourcePath, medium.Path).ReadAllBytes();
                        break;
                    case "Disk":
                        var entry = adfFiles!.GetValueOrDefault(AdfKey(file.SourcePath)) ?? throw Missing(file, medium);
                        bytes = adf!.ReadFileContentByPath(entry.AmigaPath);
                        if (file.Decompress)
                            bytes = PowerShellZip.UnixCompressZ.Decompress(bytes);
                        break;
                    case "CD":
                        fromCd.Add((file, destination));
                        break;
                }

                if (file.ProtectionBits.Length > 0 && destination is not null)
                    drives.SetProtection(destination, file.ProtectionBits);

                if (bytes is not null)
                    Keep(file, destination, bytes, drives, backdrop, result);
            }

            if (cdPath is not null && fromCd.Count > 0)
            {
                var byPath = fromCd.ToLookup(f => f.File.SourcePath, StringComparer.OrdinalIgnoreCase);
                foreach (var item in ISOExtractor.GetBatch(cdPath, fromCd.Select(f => f.File.SourcePath).ToArray()).Items)
                    foreach (var (file, destination) in byPath[item.Path])
                        Keep(file, destination, item.Bytes, drives, backdrop, result);
            }
        }
        finally
        {
            inner?.Dispose();
        }
        return result;
    }

    // What happens to a file once it's read.
    private static void Keep(OsFile file, string? destination, byte[] bytes, InterimDrives drives, bool backdrop, OsInstallResult result)
    {
        if (file.ScriptModify)
            result.Scripts.Add(new ScriptToChange(file.DestinationPath, destination ?? "", bytes));
        else if (file.DefaultIcon)
        {
            result.DefaultIcons.Add(new DefaultIcon(file.SourceLocation, file.SourcePath, bytes));
            if (destination is not null)
                drives.Write(destination, bytes);
        }
        else if (file.ModifyInfoFile)
            result.IconsToChange.Add(new IconToChange(bytes, file.SourceLocation, file.SourcePath, destination ?? ""));
        else if (file.OsPrefsFile.Equals("WBPrefs", StringComparison.OrdinalIgnoreCase))
        {
            var prefs = (byte[])bytes.Clone();
            prefs[51] = backdrop ? (byte)1 : (byte)0;   // Get-BackdropPrefs
            drives.Write(destination!, prefs);
        }
        else
            drives.Write(destination!, bytes);
    }

    // The ADF reader joins folders with Path.Combine ('\' on Windows, '/' elsewhere); the input data
    // mostly uses '\' but has "Update/Disk.info" (issue 21). Both sides use '/' here.
    private static string AdfKey(string path) => path.Replace('\\', '/');

    private static AmigaLha.LhaEntry Entry(AmigaLha.LhaArchive archive, string sourcePath, string archivePath) =>
        archive[sourcePath.Replace('\\', Path.DirectorySeparatorChar)]
        ?? throw new FileNotFoundException($"{sourcePath} isn't in {Path.GetFileName(archivePath)}.");

    private static FileNotFoundException Missing(OsFile file, MediumToUse medium) =>
        new($"{file.SourcePath} isn't on {Path.GetFileName(medium.Path)}.");
}
