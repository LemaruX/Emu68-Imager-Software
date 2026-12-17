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
        var moved = locations
            .Where(l => !string.Equals(l.Drive, l.DefaultDrive, StringComparison.OrdinalIgnoreCase)
                        || !string.Equals(l.Path, l.DefaultPath, StringComparison.OrdinalIgnoreCase))
            .GroupBy(l => l.PackageName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);

        var files = new List<PackageFile>();
        foreach (var row in sheet["PackagestoInstall"])
        {
            var name = row["PackageName"];
            if (!wanted.Contains(name) || !IsFor(row, choices))
                continue;

            var drive = row["DrivetoInstall"];
            var destination = row["DestinationPath"];
            if (moved.TryGetValue(name, out var to) && to.DefaultPath.Length > 0 && destination.Contains(to.DefaultPath, StringComparison.Ordinal))
            {
                if (!string.Equals(to.Path, to.DefaultPath, StringComparison.OrdinalIgnoreCase))
                    destination = destination.Replace(to.DefaultPath, to.Path, StringComparison.Ordinal);
                if (!string.Equals(to.Drive, to.DefaultDrive, StringComparison.OrdinalIgnoreCase))
                    drive = to.Drive;
            }

            files.Add(new PackageFile(name, row["SourceType"], row["SourceLocation"], row["SourcePath"],
                row["ArchiveinArchiveName"], drive, destination, row.GetBool("ModifyInfoFile")));
        }
        return files;
    }

    private static bool IsFor(InputDataRow row, FileChoices choices)
    {
        var language = row["Language"];
        if (language.Length > 0 && !choices.Languages.Contains(language, StringComparer.OrdinalIgnoreCase))
            return false;
        if (!row["KickstartVersion"].Split(',').Select(v => v.Trim()).Contains(choices.KickstartVersion, StringComparer.OrdinalIgnoreCase))
            return false;
        var iconSet = row["IconSet"];
        return iconSet.Length == 0 || iconSet.Equals("Any", StringComparison.OrdinalIgnoreCase) || string.Equals(iconSet, choices.IconSet, StringComparison.OrdinalIgnoreCase);
    }
}
