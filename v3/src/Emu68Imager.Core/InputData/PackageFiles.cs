// The files each installed package puts on the Amiga drives: the PackagestoInstall table of the
// input data, read the way the current imager's Get-InputFileCSV and Get-InstallRequirements do.
// - A row is kept when its KickstartVersion list has the Workbench version, its Language (if any)
//   is one of the chosen languages, and its IconSet is empty, "Any" or the chosen set.
// - When the user moved a package on the Software page, rows whose DestinationPath contains the
//   package's usual folder have that folder replaced by the new one, and a new drive replaces
//   DrivetoInstall. Other rows of the package (catalogs, for example) stay where they are.
// Difference: the current imager changes its loaded copy of the table as it does this, so a
// later change to the folder in the same session is ignored (issue 16). Here the table is never
// changed. A change of letter case alone doesn't count as a move, as in the current imager.
namespace Emu68Imager.Core.InputData;

/// <param name="SourceLocation">The downloaded or supplied file the file comes from.</param>
/// <param name="SourcePath">The file's path inside SourceLocation. May contain * to match several.</param>
/// <param name="ArchiveInArchive">When set, SourcePath is inside this archive within SourceLocation.</param>
/// <param name="Drive">The Amiga drive it goes on, e.g. "System".</param>
/// <param name="DestinationPath">Where it goes on that drive.</param>
/// <param name="ModifyInfoFile">Whether the file is an icon to be changed rather than copied as it is.</param>
public sealed record PackageFile(
    string PackageName, string SourceType, string SourceLocation, string SourcePath, string ArchiveInArchive,
    string Drive, string DestinationPath, bool ModifyInfoFile);

/// <summary>Where the user put a package that can be moved, and where it usually goes.</summary>
public sealed record PackageLocation(string PackageName, string DefaultDrive, string DefaultPath, string Drive, string Path);

/// <param name="Path">The folder on the drive, e.g. "Programs\AmigaAMP".</param>
/// <param name="CreateIcon">Whether the folder gets a drawer icon (CreateInfoFile).</param>
public sealed record PackageFolder(string Drive, string Path, bool CreateIcon);

/// <summary>One InfoFiles row: how an icon kept by the install steps is changed before it's written.</summary>
/// <param name="DestinationPath">Where the icon goes on <paramref name="Drive"/>.</param>
/// <param name="IconType">ModifyInfoFileType: "FALSE", or the icon type to give it ("Drawer", "Disk", ...).</param>
/// <param name="ToolTypes">ModifyInfoFileTooltype: "Replace" or "Modify".</param>
/// <param name="ToolTypeFile">PathtoRevisedToolTypeInfo: the OldValue;NewValue file under AmigaFiles in SupportingFiles.zip.</param>
public sealed record InfoFileChange(string Drive, string DestinationPath, string IconType, string ToolTypes, string ToolTypeFile);

/// <summary>One ScriptModify row: a change to an Amiga script on the System drive.</summary>
/// <param name="Script">ModifyScript: the script, e.g. "S\Startup-Sequence".</param>
/// <param name="Action">ModifyScriptAction: "Add", "InjectBefore", "InjectAfter" or "Remove".</param>
/// <param name="StartPoint">ScriptEditStartPoint: the line to add before or after, or where removing starts.</param>
/// <param name="EndPoint">ScriptEditEndPoint: where removing ends.</param>
/// <param name="LinesFile">ScriptPathtoChanges: the lines to add, under AmigaFiles\System in SupportingFiles.zip.</param>
/// <param name="Arexx">ScriptArexxFlag: the script is ARexx, so comments are /* */.</param>
public sealed record ScriptChange(
    string InstallOrder, string Script, string Action, string StartPoint, string EndPoint, string LinesFile, bool Arexx);

/// <summary>One FileContentsModifyPath row: a script whose [PATH] becomes the folder its package was put in.</summary>
/// <param name="SourcePath">The script, under AmigaFiles in SupportingFiles.zip.</param>
/// <param name="DestinationPath">Where it goes on the System drive.</param>
/// <param name="Drive">The package's drive.</param>
/// <param name="Path">The package's folder on that drive.</param>
public sealed record PathScript(string SourceType, string SourcePath, string DestinationPath, string Drive, string Path);

/// <param name="KickstartVersion">KickstartVersiontoUse, e.g. "3.2.3".</param>
/// <param name="Languages">The chosen languages, English included.</param>
/// <param name="IconSet">SelectedIconSet.</param>
public sealed record FileChoices(string KickstartVersion, IReadOnlyCollection<string> Languages, string IconSet);

public static class PackageFiles
{
    /// <summary>The files of the given packages, in table order.</summary>
    /// <param name="packages">The packages to install (the selected ones from <see cref="PackageCatalog.ToInstall"/>).</param>
    /// <param name="locations">Where the user put the packages that can be moved.</param>
    public static IReadOnlyList<PackageFile> For(
        InputDataSheet sheet, IEnumerable<string> packages, FileChoices choices, IEnumerable<PackageLocation> locations)
    {
        var wanted = packages.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var moved = Moved(locations);

        var files = new List<PackageFile>();
        foreach (var row in sheet["PackagestoInstall"])
        {
            var name = row["PackageName"];
            if (!wanted.Contains(name) || !IsFor(row, choices))
                continue;

            var (drive, destination) = MoveTo(moved.GetValueOrDefault(name), row["DrivetoInstall"], row["DestinationPath"]);

            files.Add(new PackageFile(name, row["SourceType"], row["SourceLocation"], row["SourcePath"],
                row["ArchiveinArchiveName"], drive, destination, row.GetBool("ModifyInfoFile")));
        }
        return files;
    }

    /// <summary>
    /// The folders to make for the given packages, in order: the FoldersToAdd rows of the packages,
    /// then every level of the new folder of each moved package (with a drawer icon), as the
    /// current imager's Get-InstallRequirements and Get-NewInstallPathFolders give them.
    /// </summary>
    /// <remarks>
    /// Differences: only the packages given count, so unticked packages get no folders (issue 15);
    /// a moved package's FoldersToAdd rows move with it (issue 17); and a folder listed twice is
    /// listed once, with an icon if either asked for one.
    /// </remarks>
    /// <param name="packages">The packages to install (the selected ones from <see cref="PackageCatalog.ToInstall"/>).</param>
    /// <param name="locations">Where the user put the packages that can be moved.</param>
    public static IReadOnlyList<PackageFolder> Folders(
        InputDataSheet sheet, IEnumerable<string> packages, string kickstartVersion, IEnumerable<PackageLocation> locations)
    {
        var wanted = packages.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var moved = Moved(locations).Where(m => wanted.Contains(m.Key)).ToDictionary(StringComparer.OrdinalIgnoreCase);

        var folders = new List<PackageFolder>();
        void Add(string drive, string path, bool icon)
        {
            var i = folders.FindIndex(f => f.Drive.Equals(drive, StringComparison.OrdinalIgnoreCase)
                                           && f.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
            if (i < 0)
                folders.Add(new PackageFolder(drive, path, icon));
            else if (icon)
                folders[i] = folders[i] with { CreateIcon = true };
        }

        foreach (var row in sheet["FoldersToAdd"])
        {
            var name = row["PackageName"];
            if (!wanted.Contains(name) || !Has(row["KickstartVersion"], kickstartVersion))
                continue;
            var (drive, path) = MoveTo(moved.GetValueOrDefault(name), row["DrivetoInstall"], row["LocationtoInstall"]);
            Add(drive, path, row.GetBool("CreateInfoFile"));
        }

        foreach (var to in moved.Values)
        {
            var parts = to.Path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
            for (var i = 1; i <= parts.Length; i++)
                Add(to.Drive, string.Join('\\', parts[..i]), true);
        }
        return folders;
    }

    /// <summary>
    /// The icon changes for the given packages (the InfoFiles rows, as Get-InstallRequirements lists
    /// them), with a moved package's rows moved as its files are (Get-InputFileCSV).
    /// </summary>
    /// <remarks>Only the packages given count, as for <see cref="Folders"/> (issue 15).</remarks>
    public static IReadOnlyList<InfoFileChange> InfoFileChanges(
        InputDataSheet sheet, IEnumerable<string> packages, string kickstartVersion, IEnumerable<PackageLocation> locations)
    {
        var wanted = packages.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var moved = Moved(locations).Where(m => wanted.Contains(m.Key)).ToDictionary(StringComparer.OrdinalIgnoreCase);
        var changes = new List<InfoFileChange>();
        foreach (var row in sheet["InfoFiles"])
        {
            var name = row["PackageName"].Trim();
            if (!wanted.Contains(name) || !Has(row["KickstartVersion"], kickstartVersion))
                continue;
            var (drive, path) = MoveTo(moved.GetValueOrDefault(name), row["DrivetoInstall"], row["DestinationPath"]);
            changes.Add(new InfoFileChange(drive, path, row["ModifyInfoFileType"], row["ModifyInfoFileTooltype"], row["PathtoRevisedToolTypeInfo"]));
        }
        return changes;
    }

    /// <summary>The ScriptModify rows of the given packages, in table order (Get-InstallRequirements).</summary>
    /// <remarks>Only the packages given count, as for <see cref="Folders"/> (issue 15).</remarks>
    public static IReadOnlyList<ScriptChange> ScriptChanges(InputDataSheet sheet, IEnumerable<string> packages, string kickstartVersion)
    {
        var wanted = packages.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return sheet["ScriptModify"]
            .Where(r => wanted.Contains(r["PackageName"]) && Has(r["KickstartVersion"], kickstartVersion))
            .Select(r => new ScriptChange(r["InstallOrder"], r["ModifyScript"], r["ModifyScriptAction"], r["ScriptEditStartPoint"],
                r["ScriptEditEndPoint"], r["ScriptPathtoChanges"], r.GetBool("ScriptArexxFlag")))
            .ToList();
    }

    /// <summary>
    /// The FileContentsModifyPath rows of the given packages, each with the drive and folder its
    /// package is in: where the user put it, or else the Packages table's usual place
    /// (Get-InputFileCSV gives every row its package's drive and folder).
    /// </summary>
    /// <remarks>Only the packages given count, as for <see cref="Folders"/> (issue 15).</remarks>
    public static IReadOnlyList<PathScript> PathScripts(
        InputDataSheet sheet, IEnumerable<string> packages, string kickstartVersion, IEnumerable<PackageLocation> locations)
    {
        var wanted = packages.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var placed = locations.GroupBy(l => l.PackageName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
        var usual = sheet["Packages"].GroupBy(r => r["PackageName"], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

        var scripts = new List<PathScript>();
        foreach (var row in sheet["FileContentsModifyPath"])
        {
            var name = row["PackageName"].Trim();
            if (!wanted.Contains(name) || !Has(row["KickstartVersion"], kickstartVersion))
                continue;
            var (drive, path) = placed.TryGetValue(name, out var at) ? (at.Drive, at.Path)
                : usual.TryGetValue(name, out var package) ? (package["PackageDefaultDrive"], package["PackageDefaultPath"])
                : throw new InvalidOperationException($"The input data has no package called {name} for {row["DestinationPath"]}.");
            scripts.Add(new PathScript(row["SourceType"], row["SourcePath"], row["DestinationPath"], drive, path));
        }
        return scripts;
    }

    // The packages the user moved, by name. A change of letter case alone isn't a move.
    private static Dictionary<string, PackageLocation> Moved(IEnumerable<PackageLocation> locations) => locations
        .Where(l => !string.Equals(l.Drive, l.DefaultDrive, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(l.Path, l.DefaultPath, StringComparison.OrdinalIgnoreCase))
        .GroupBy(l => l.PackageName, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

    // Where a path of a package goes once the package is moved: its usual folder, wherever it is
    // in the path, becomes the new one, and the new drive is used. Paths outside the usual folder
    // stay where they are.
    private static (string Drive, string Path) MoveTo(PackageLocation? to, string drive, string path)
    {
        if (to is null || to.DefaultPath.Length == 0 || !path.Contains(to.DefaultPath, StringComparison.Ordinal))
            return (drive, path);
        if (!string.Equals(to.Path, to.DefaultPath, StringComparison.OrdinalIgnoreCase))
            path = path.Replace(to.DefaultPath, to.Path, StringComparison.Ordinal);
        if (!string.Equals(to.Drive, to.DefaultDrive, StringComparison.OrdinalIgnoreCase))
            drive = to.Drive;
        return (drive, path);
    }

    private static bool Has(string cell, string value) =>
        cell.Split(',').Select(v => v.Trim()).Contains(value, StringComparer.OrdinalIgnoreCase);

    /// <summary>Get-InputFileCSV's Language, KickstartVersion and IconSet filters (each only where the table has the column).</summary>
    internal static bool IsFor(InputDataRow row, FileChoices choices)
    {
        var language = row["Language"];
        if (language.Length > 0 && !choices.Languages.Contains(language, StringComparer.OrdinalIgnoreCase))
            return false;
        if (row.Has("KickstartVersion") && !Has(row["KickstartVersion"], choices.KickstartVersion))
            return false;
        var iconSet = row["IconSet"];
        return iconSet.Length == 0 || iconSet.Equals("Any", StringComparison.OrdinalIgnoreCase) || string.Equals(iconSet, choices.IconSet, StringComparison.OrdinalIgnoreCase);
    }
}
