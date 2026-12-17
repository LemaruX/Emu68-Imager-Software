// The user's own Roadshow, Picasso96 and Miami files, which replace the demo or shareware ones when
// found, as the current imager's Confirm-UserFiles looks for them (upstream Development). A folder
// that doesn't exist just has nothing in it.
using System.Text.RegularExpressions;
using Emu68Imager.Core.Archives;
using Emu68Imager.Core.InputData;

namespace Emu68Imager.Core.Install;

public static partial class UserFiles
{
    [GeneratedRegex(@"Roadshow-1\.", RegexOptions.IgnoreCase)]
    private static partial Regex RoadshowName();

    [GeneratedRegex(@"Workbench\\Libs\\020\\bsdsocket\.library", RegexOptions.IgnoreCase)]
    private static partial Regex RoadshowLibrary();

    /// <summary>The full Roadshow archive ("Roadshow-1.x….lha"), or null.</summary>
    public static string? FindRoadshow(string folder) =>
        Archives(folder, name => RoadshowName().IsMatch(name))
            .FirstOrDefault(path => Names(path).Any(RoadshowLibrary().IsMatch));

    /// <summary>
    /// An archive with "Picasso" in its name that holds every file the full Picasso96 rows name for
    /// these choices, or null. There are no such rows for Workbench 3.1 and 3.9, so there is no full
    /// Picasso96 for them; the current imager takes any archive then (issue 30).
    /// </summary>
    public static string? FindPicasso96(string folder, InputDataSheet sheet, FileChoices choices)
    {
        var wanted = sheet["PackagestoInstall"]
            .Where(r => r["PackageName"] == "Picasso96 - Full" && r["SourceType"] == "UserFiles - Local - Archive"
                && PackageFiles.IsFor(r, choices))
            .Select(r => r["SourcePath"].Replace('/', '\\'))
            .ToList();
        if (wanted.Count == 0)
            return null;
        return Archives(folder, name => name.Contains("Picasso", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault(path =>
            {
                var names = Names(path).ToHashSet(StringComparer.OrdinalIgnoreCase);
                return wanted.All(names.Contains);
            });
    }

    /// <summary>The first folder with all three Miami key files, of their right sizes, or null.</summary>
    public static string? FindMiami(string folder)
    {
        if (!Directory.Exists(folder))
            return null;
        (string Name, long Size)[] keys = [("MIAMI.KEY1", 2048), ("MIAMI.KEY2", 2048), ("MIAMIDX.KEY", 4096)];
        return FileSearch.Below(folder)
            .GroupBy(f => f.DirectoryName!, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(files => keys.All(key =>
                files.Any(f => f.Name.Equals(key.Name, StringComparison.OrdinalIgnoreCase) && f.Length == key.Size)))
            ?.Key;
    }

    /// <summary>
    /// Where the selected packages that aren't downloaded come from (Get-PackageLocalList), in the
    /// order of the PackageSources table, which is the order they're installed in. A package whose
    /// user files weren't found is left out.
    /// </summary>
    /// <param name="shippedFolder">The archives that come with the imager (Roadshow-Demo.lha).</param>
    /// <param name="found">The user's files by package name, e.g. "Roadshow - Full".</param>
    public static IReadOnlyList<LocalSource> LocalSources(InputDataSheet sheet, IEnumerable<string> selectedPackages,
        string shippedFolder, IReadOnlyDictionary<string, string> found)
    {
        var selected = selectedPackages.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sources = new List<LocalSource>();
        foreach (var row in sheet["PackageSources"].Where(r => selected.Contains(r["PackageName"])))
        {
            var name = row["PackageName"];
            var type = row["SourceType"];
            if (type.Equals("Local - Archive", StringComparison.OrdinalIgnoreCase))
                sources.Add(new LocalSource(name, Path.Combine(shippedFolder, row["SourceLocation"])));
            else if (type.StartsWith("UserFiles - Local - ", StringComparison.OrdinalIgnoreCase) && found.TryGetValue(name, out var path))
                sources.Add(new LocalSource(name, path));
        }
        return sources;
    }

    private static IEnumerable<string> Archives(string folder, Func<string, bool> nameMatches) =>
        !Directory.Exists(folder)
            ? []
            : FileSearch.Below(folder)
                .Where(f => f.Extension.Equals(".lha", StringComparison.OrdinalIgnoreCase) && nameMatches(f.Name))
                .Select(f => f.FullName);

    private static IReadOnlyList<string> Names(string path)
    {
        using var archive = PackageArchive.Open(path);
        return archive.NamesForWildcards;
    }
}
